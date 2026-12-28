import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { PaymentFacadeService } from '../payments/payment-facade.service';
import { PaymentCategory } from '../payments/payment.models';
import { TranslatePipe } from '../../i18n/translate.pipe';

@Component({
  selector: 'app-admin-categories-page',
  templateUrl: './admin-categories-page.component.html',
  standalone: true,
  imports: [DatePipe, FormsModule, TranslatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminCategoriesPageComponent {
  readonly paymentFacade = inject(PaymentFacadeService);

  /** Code suggestion derived from the name, used as placeholder (e.g. "Groceries" → "GROC"). */
  readonly suggestedCode = computed(() => {
    const letters = this.paymentFacade
      .categoryForm()
      .name.replace(/[^a-zA-Z]/g, '')
      .toUpperCase();
    return letters.slice(0, 4) || 'HOME';
  });

  onCodeChanged(value: string): void {
    this.paymentFacade.updateCategoryForm({
      code: (value ?? '').toUpperCase().replace(/\s+/g, ''),
    });
  }

  onNameChanged(value: string): void {
    this.paymentFacade.updateCategoryForm({ name: value });
  }

  edit(category: PaymentCategory): void {
    this.paymentFacade.startCategoryEdit(category);
    setTimeout(() => {
      const element = document.getElementById('category-name') as HTMLInputElement | null;
      element?.closest('form')?.scrollIntoView({ behavior: 'smooth', block: 'start' });
      element?.focus({ preventScroll: true });
    });
  }
}
