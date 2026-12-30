import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '../../i18n/translate.pipe';

/**
 * Placeholder for the investments section (ETF positions, purchases and valuations).
 * Until it exists, investments are tracked as "Investments" accounts in the net worth page.
 */
@Component({
  selector: 'app-investments-page',
  standalone: true,
  imports: [RouterLink, TranslatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <main class="content-stack">
      <header class="page-header">
        <div>
          <p class="eyebrow">{{ 'investments.eyebrow' | t }}</p>
          <h1 class="page-title">{{ 'investments.title' | t }}</h1>
          <p class="muted-copy page-subtitle">{{ 'investments.subtitle' | t }}</p>
        </div>
      </header>

      <section class="callout callout-info">
        <div>
          <strong>{{ 'investments.comingSoon' | t }}</strong>
          <p>{{ 'investments.comingSoonText' | t }}</p>
        </div>
        <a class="secondary-button" routerLink="/net-worth">{{ 'investments.toNetWorth' | t }}</a>
      </section>
    </main>
  `,
})
export class InvestmentsPageComponent {}
