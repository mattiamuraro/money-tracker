import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { I18nService } from '../../i18n/i18n.service';
import { TranslatePipe } from '../../i18n/translate.pipe';

/**
 * Previous / next month stepper with a native month picker and a shortcut back to the current month.
 * Works with `YYYY-MM` strings.
 */
@Component({
  selector: 'app-month-navigator',
  standalone: true,
  imports: [TranslatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="month-nav" role="group" [attr.aria-label]="'month.group' | t">
      <button
        class="month-nav-step"
        type="button"
        [attr.aria-label]="'month.previous' | t"
        (click)="shift(-1)"
      >
        ‹
      </button>
      <label class="month-nav-label">
        <span class="month-nav-text">{{ label() }}</span>
        <input
          class="month-nav-input"
          type="month"
          [attr.aria-label]="'month.pick' | t"
          [value]="month()"
          (change)="pick($event)"
          (click)="openPicker($event)"
        />
      </label>
      <button
        class="month-nav-step"
        type="button"
        [attr.aria-label]="'month.next' | t"
        (click)="shift(1)"
      >
        ›
      </button>
      @if (!isCurrentMonth()) {
        <button class="month-nav-today" type="button" (click)="monthChange.emit(currentMonth())">
          {{ 'month.current' | t }}
        </button>
      }
    </div>
  `,
})
export class MonthNavigatorComponent {
  private readonly i18n = inject(I18nService);
  readonly month = input.required<string>();
  readonly monthChange = output<string>();

  readonly currentMonth = computed(() => toMonthValue(new Date()));
  readonly isCurrentMonth = computed(() => this.month() === this.currentMonth());
  readonly label = computed(() => {
    const parsed = new Date(`${this.month()}-01T00:00:00`);
    if (Number.isNaN(parsed.getTime())) return this.month();
    return new Intl.DateTimeFormat(this.i18n.locale, { month: 'long', year: 'numeric' }).format(
      parsed,
    );
  });

  shift(delta: number): void {
    const [year, month] = this.month().split('-').map(Number);
    if (!year || !month) return;
    this.monthChange.emit(toMonthValue(new Date(year, month - 1 + delta, 1)));
  }

  openPicker(event: Event): void {
    const element = event.target as HTMLInputElement & { showPicker?: () => void };
    try {
      element.showPicker?.();
    } catch {
      // showPicker can throw when not triggered by a user gesture; the native input still works.
    }
  }

  pick(event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    if (/^\d{4}-\d{2}$/.test(value)) this.monthChange.emit(value);
  }
}

export function toMonthValue(date: Date): string {
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}`;
}
