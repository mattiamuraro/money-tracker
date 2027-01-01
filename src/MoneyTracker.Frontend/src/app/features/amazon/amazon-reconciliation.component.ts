import { ChangeDetectionStrategy, Component, LOCALE_ID, inject, signal } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { DomSanitizer } from '@angular/platform-browser';
import { TranslatePipe } from '../../i18n/translate.pipe';
import { TranslationKey } from '../../i18n/translations/en';
import { AmazonFacadeService } from './amazon-facade.service';
import {
  AMAZON_BOOKMARKLET_SOURCE,
  AMAZON_TRANSACTIONS_URL,
  amazonBookmarkletHref,
} from './amazon-bookmarklet';
import { AmazonCharge, AmazonWizardStep } from './amazon.models';

@Component({
  selector: 'app-amazon-reconciliation',
  templateUrl: './amazon-reconciliation.component.html',
  styleUrl: './amazon-reconciliation.component.css',
  standalone: true,
  imports: [CurrencyPipe, DatePipe, FormsModule, TranslatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
/** Amazon reconciliation wizard, shown as a tab of the transactions page. */
export class AmazonReconciliationComponent {
  readonly facade = inject(AmazonFacadeService);
  private readonly localeId = inject(LOCALE_ID);

  readonly steps: { step: AmazonWizardStep; label: TranslationKey }[] = [
    { step: 1, label: 'amazon.step1' },
    { step: 2, label: 'amazon.step2' },
    { step: 3, label: 'amazon.step3' },
  ];

  /** Our own constant code: Angular would otherwise neutralise the `javascript:` URL. */
  readonly bookmarkletHref = inject(DomSanitizer).bypassSecurityTrustUrl(amazonBookmarkletHref());
  readonly bookmarkletSource = AMAZON_BOOKMARKLET_SOURCE;
  readonly transactionsUrl = AMAZON_TRANSACTIONS_URL;
  readonly showSource = signal(false);
  readonly showIgnored = signal(false);

  constructor() {
    void this.facade.ensureLoaded();
  }

  orderUrl(charge: AmazonCharge): string {
    return `https://www.amazon.it/gp/your-account/order-details?orderID=${encodeURIComponent(charge.orderNumber)}`;
  }

  /** Short label of a charge for the drop-downs: date, amount and first product. */
  chargeLabel(charge: AmazonCharge): string {
    const [year, month, day] = charge.chargeDate.split('-');
    const amount = charge.amount.toLocaleString(this.locale(), {
      style: 'currency',
      currency: 'EUR',
    });
    const product = charge.items[0]?.title ?? charge.orderNumber;
    const more = charge.items.length > 1 ? ` (+${charge.items.length - 1})` : '';
    const text = `${day}/${month}/${year} · ${amount} · ${product}${more}`;
    return text.length > 110 ? `${text.slice(0, 109)}…` : text;
  }

  products(charge: AmazonCharge): string {
    return charge.items.length
      ? charge.items.map((item) => item.title).join(' · ')
      : charge.orderNumber;
  }

  paymentLabel(payment: { date: string; amount: number; description: string }): string {
    const [year, month, day] = payment.date.split('-');
    const amount = payment.amount.toLocaleString(this.locale(), {
      style: 'currency',
      currency: 'EUR',
    });
    return `${day}/${month}/${year} · ${amount} · ${payment.description}`;
  }

  onPaste(event: ClipboardEvent): void {
    const text = event.clipboardData?.getData('text') ?? '';
    if (!text.trim()) return;
    event.preventDefault();
    void this.facade.importText(text);
  }

  async onFile(event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (file) await this.facade.importText(await file.text());
  }

  /** The bookmarklet must be dragged to the bookmarks bar, not run inside Money Tracker. */
  preventRun(event: Event): void {
    event.preventDefault();
  }

  private locale(): string {
    return this.localeId;
  }
}
