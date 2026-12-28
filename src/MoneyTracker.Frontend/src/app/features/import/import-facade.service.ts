import { Injectable, computed, inject, signal } from '@angular/core';
import { MoneyTrackerApiService } from '../../money-tracker-api.service';
import { NotificationService } from '../../shared/services/notification.service';
import { getApiErrorMessage } from '../../shared/utils/api-error';
import { I18nService } from '../../i18n/i18n.service';
import { PaymentFacadeService } from '../payments/payment-facade.service';
import {
  ImportRowFilter,
  MAX_IMPORT_FILE_BYTES,
  TransactionImportPreview,
  TransactionImportResult,
  TransactionImportRow,
} from './import.models';

/** Rows rendered at once; the counters above the table always cover the whole file. */
export const MAX_VISIBLE_IMPORT_ROWS = 200;

/**
 * State of the import page: chosen file → server preview → confirmed import.
 * Provided by the page, so leaving the page discards the selection.
 */
@Injectable()
export class ImportFacadeService {
  private readonly api = inject(MoneyTrackerApiService);
  private readonly notifications = inject(NotificationService);
  private readonly i18n = inject(I18nService);
  private readonly paymentFacade = inject(PaymentFacadeService);

  readonly file = signal<File | null>(null);
  readonly preview = signal<TransactionImportPreview | null>(null);
  readonly result = signal<TransactionImportResult | null>(null);
  readonly isAnalyzing = signal(false);
  readonly isImporting = signal(false);
  readonly isDownloadingTemplate = signal(false);
  readonly includePossibleDuplicates = signal(false);
  readonly filter = signal<ImportRowFilter>('all');

  readonly fileErrors = computed(() => this.preview()?.fileErrors ?? []);

  /** A workbook with one tab per month: the table then shows which sheet each row comes from. */
  readonly isMultiSheet = computed(() => (this.preview()?.sheets.length ?? 0) > 1);

  /** Rows that the import would store with the current options. */
  readonly importCount = computed(() => {
    const preview = this.preview();
    if (!preview || preview.fileErrors.length) return 0;
    return (
      preview.validCount + (this.includePossibleDuplicates() ? preview.possibleDuplicateCount : 0)
    );
  });

  readonly canImport = computed(() => {
    const preview = this.preview();
    return (
      !!preview &&
      !!this.file() &&
      preview.fileErrors.length === 0 &&
      preview.invalidCount === 0 &&
      this.importCount() > 0 &&
      !this.isImporting()
    );
  });

  readonly filteredRows = computed<TransactionImportRow[]>(() => {
    const rows = this.preview()?.rows ?? [];
    const filter = this.filter();
    return filter === 'all' ? rows : rows.filter((row) => row.status === filter);
  });

  readonly visibleRows = computed(() => this.filteredRows().slice(0, MAX_VISIBLE_IMPORT_ROWS));

  async downloadTemplate(): Promise<void> {
    this.isDownloadingTemplate.set(true);
    try {
      const blob = await this.api.downloadImportTemplate();
      saveBlob(blob, this.i18n.t('import.templateFileName'));
    } catch (error) {
      this.notifications.error(getApiErrorMessage(error, this.i18n.t('import.templateFailed')));
    } finally {
      this.isDownloadingTemplate.set(false);
    }
  }

  async selectFile(file: File | null): Promise<void> {
    this.reset();
    if (!file) return;

    if (file.size > MAX_IMPORT_FILE_BYTES) {
      this.notifications.error(this.i18n.t('import.fileTooLarge'));
      return;
    }

    this.file.set(file);
    this.isAnalyzing.set(true);
    try {
      const preview = await this.api.previewTransactionImport(file);
      this.preview.set(preview);
      // Start from the rows that need attention.
      this.filter.set(preview.invalidCount > 0 ? 'invalid' : 'all');
    } catch (error) {
      this.file.set(null);
      this.notifications.error(getApiErrorMessage(error, this.i18n.t('import.previewFailed')));
    } finally {
      this.isAnalyzing.set(false);
    }
  }

  async confirmImport(): Promise<void> {
    const file = this.file();
    if (!file || !this.canImport()) return;

    this.isImporting.set(true);
    try {
      const result = await this.api.importTransactions(file, this.includePossibleDuplicates());
      this.reset();
      this.result.set(result);
      if (result.createdCategories.length) {
        await this.paymentFacade.loadCategoriesOnly(true);
      }
    } catch (error) {
      this.notifications.error(getApiErrorMessage(error, this.i18n.t('import.importFailed')));
    } finally {
      this.isImporting.set(false);
    }
  }

  setFilter(filter: ImportRowFilter): void {
    this.filter.set(filter);
  }

  setIncludePossibleDuplicates(value: boolean): void {
    this.includePossibleDuplicates.set(value);
  }

  reset(): void {
    this.file.set(null);
    this.preview.set(null);
    this.result.set(null);
    this.includePossibleDuplicates.set(false);
    this.filter.set('all');
  }
}

function saveBlob(blob: Blob, fileName: string): void {
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = fileName;
  document.body.appendChild(link);
  link.click();
  link.remove();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}
