import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { TranslatePipe, TranslatePluralPipe } from '../../i18n/translate.pipe';
import { Receivable } from './receivable.models';
import { ReceivableFacadeService } from './receivable-facade.service';

@Component({
  selector: 'app-receivables-page',
  templateUrl: './receivables-page.component.html',
  standalone: true,
  imports: [CurrencyPipe, DatePipe, FormsModule, RouterLink, TranslatePipe, TranslatePluralPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReceivablesPageComponent {
  readonly facade = inject(ReceivableFacadeService);
  readonly showClosed = signal(false);

  constructor() {
    void this.facade.load();
  }

  edit(receivable: Receivable): void {
    this.facade.startEdit(receivable);
    setTimeout(() => {
      const element = document.getElementById('receivable-description') as HTMLInputElement | null;
      element?.closest('form')?.scrollIntoView({ behavior: 'smooth', block: 'start' });
      element?.focus({ preventScroll: true });
    });
  }
}
