import { Injectable, computed, inject, signal } from '@angular/core';
import { formatCurrency, formatDate } from '@angular/common';
import { MoneyTrackerApiService } from '../../money-tracker-api.service';
import { I18nService } from '../../i18n/i18n.service';
import { ConfirmationDialogService } from '../../shared/services/confirmation-dialog.service';
import { NotificationService } from '../../shared/services/notification.service';
import { getApiErrorMessage } from '../../shared/utils/api-error';
import { AccountFacadeService } from './account-facade.service';
import { ProjectionBenchmark } from './account.models';

/** The year a target saved today refers to: the current one, or the next one in December. */
export const benchmarkTargetYear = (today = new Date()): number =>
  today.getMonth() === 11 ? today.getFullYear() + 1 : today.getFullYear();

/**
 * Year targets: the year-end projection frozen (usually at the start of the year) and used as a
 * benchmark for the year-end projections shown later.
 */
@Injectable({ providedIn: 'root' })
export class ProjectionBenchmarkFacadeService {
  private readonly api = inject(MoneyTrackerApiService);
  private readonly i18n = inject(I18nService);
  private readonly notifications = inject(NotificationService);
  private readonly confirmation = inject(ConfirmationDialogService);
  private readonly accounts = inject(AccountFacadeService);

  readonly benchmarks = signal<ProjectionBenchmark[]>([]);
  readonly isSaving = signal(false);
  readonly loadError = signal<string | null>(null);

  readonly targetYear = signal(benchmarkTargetYear());
  /** Target of the year a save would write, if already saved. */
  readonly currentTarget = computed(
    () => this.benchmarks().find((b) => b.year === this.targetYear()) ?? null,
  );
  /** Target to compare with the horizon projection: the one ending on the horizon date. */
  readonly horizonBenchmark = computed(
    () => this.benchmarks().find((b) => b.targetDate === this.accounts.horizonDate()) ?? null,
  );

  async load(): Promise<void> {
    try {
      this.benchmarks.set(await this.api.getProjectionBenchmarks());
      this.loadError.set(null);
    } catch (error) {
      this.loadError.set(getApiErrorMessage(error, this.i18n.t('benchmark.loadFailed')));
    }
  }

  /** Saves the target of `targetYear`, asking before replacing an existing one, and shows it. */
  async save(): Promise<void> {
    if (this.isSaving()) return;
    const year = this.targetYear();
    const existing = this.currentTarget();
    if (existing) {
      const confirmed = await this.confirmation.show({
        title: this.i18n.t('benchmark.replaceTitle', { year }),
        message: this.i18n.t('benchmark.replaceMessage', {
          date: this.formatDay(existing.savedOn),
          amount: this.formatAmount(existing.projectedBalance),
        }),
        confirmButtonText: this.i18n.t('benchmark.replaceConfirm'),
      });
      if (!confirmed) return;
    }

    this.isSaving.set(true);
    try {
      const saved = await this.api.saveProjectionBenchmark(this.accounts.valuation());
      this.benchmarks.update((list) =>
        [...list.filter((b) => b.year !== saved.year), saved].sort((a, b) => b.year - a.year),
      );
      this.notifications.success(this.i18n.t('benchmark.saved', { year: saved.year }));
      this.compare(saved);
    } catch (error) {
      this.notifications.error(getApiErrorMessage(error, this.i18n.t('benchmark.saveFailed')));
    } finally {
      this.isSaving.set(false);
    }
  }

  async delete(benchmark: ProjectionBenchmark): Promise<void> {
    const confirmed = await this.confirmation.show({
      title: this.i18n.t('benchmark.deleteTitle', { year: benchmark.year }),
      message: this.i18n.t('benchmark.deleteMessage'),
      confirmButtonText: this.i18n.t('common.delete'),
      isDangerous: true,
    });
    if (!confirmed) return;

    try {
      await this.api.deleteProjectionBenchmark(benchmark.year);
      this.benchmarks.update((list) => list.filter((b) => b.year !== benchmark.year));
      this.notifications.success(this.i18n.t('benchmark.deleted', { year: benchmark.year }));
    } catch (error) {
      this.notifications.error(getApiErrorMessage(error, this.i18n.t('benchmark.deleteFailed')));
    }
  }

  /** Moves the horizon projection to the end of the target year, so the two can be compared. */
  compare(benchmark: ProjectionBenchmark): void {
    if (this.accounts.horizonDate() === benchmark.targetDate) return;
    const thisYear = new Date().getFullYear();
    if (benchmark.year === thisYear) this.accounts.setHorizon({ preset: 'yearEnd' });
    else if (benchmark.year === thisYear + 1) this.accounts.setHorizon({ preset: 'nextYearEnd' });
    else this.accounts.setHorizon({ preset: 'custom', customDate: benchmark.targetDate });
  }

  private formatDay(date: string): string {
    return formatDate(`${date.slice(0, 10)}T00:00:00`, 'd MMM yyyy', this.i18n.locale);
  }

  private formatAmount(amount: number): string {
    return formatCurrency(amount, this.i18n.locale, '€', 'EUR', '1.2-2');
  }
}
