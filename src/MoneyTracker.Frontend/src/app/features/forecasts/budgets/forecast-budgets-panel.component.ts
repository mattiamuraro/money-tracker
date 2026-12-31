import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { TranslatePipe, TranslatePluralPipe } from '../../../i18n/translate.pipe';
import { Budget } from './budget.models';
import { BudgetFacadeService } from './budget-facade.service';

@Component({
  selector: 'app-forecast-budgets-panel',
  templateUrl: './forecast-budgets-panel.component.html',
  standalone: true,
  imports: [CurrencyPipe, DatePipe, FormsModule, RouterLink, TranslatePipe, TranslatePluralPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
/**
 * Budgets tab of the forecasts page: monthly envelopes for the generic spending without recurring
 * forecasts. They only matter for the projections, so they live with the forecasts.
 */
export class ForecastBudgetsPanelComponent {
  /** Loaded by the forecasts page, which also shows the budget count on the tab. */
  readonly facade = inject(BudgetFacadeService);

  /** Width of a bar segment, as a share of the budget (capped so the bar never overflows). */
  share(amount: number, budget: Budget): number {
    const base = Math.max(budget.monthlyAmount, budget.spent + budget.planned);
    return base > 0 ? (Math.max(0, amount) / base) * 100 : 0;
  }

  edit(budget: Budget): void {
    this.facade.startEdit(budget);
    setTimeout(() => {
      const element = document.getElementById('budget-name') as HTMLInputElement | null;
      element?.closest('form')?.scrollIntoView({ behavior: 'smooth', block: 'start' });
      element?.focus({ preventScroll: true });
    });
  }
}
