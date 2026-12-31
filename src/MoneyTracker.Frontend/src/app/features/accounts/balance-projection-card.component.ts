import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '../../i18n/translate.pipe';
import { TranslationKey } from '../../i18n/translations/en';
import { BalanceProjection } from './account.models';

/**
 * Projected cash at month end: starting balances + movements recorded after the balance date
 * + pending forecasts + open receivables - what is left of the monthly budgets. `compact` hides the breakdown (overview page).
 */
@Component({
  selector: 'app-balance-projection-card',
  standalone: true,
  imports: [CurrencyPipe, DatePipe, RouterLink, TranslatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <article class="widget-card projection-card" [attr.aria-busy]="loading()">
      <div class="card-heading">
        <div>
          <span class="widget-label">{{ titleKey() | t }}</span>
          @if (projection(); as p) {
            <p class="muted-copy">
              {{ 'projection.endDate' | t: { date: (p.endDate | date: 'd MMMM yyyy') ?? '' } }}
            </p>
          }
        </div>
        @if (compact()) {
          <a class="text-button" routerLink="/net-worth">{{ 'projection.manage' | t }}</a>
        }
      </div>

      @if (error(); as message) {
        <p class="inline-error" role="alert">{{ message }}</p>
      } @else if (projection(); as p) {
        @if (p.accountCount === 0) {
          <p class="projection-empty">{{ 'projection.noAccounts' | t }}</p>
          @if (compact()) {
            <a class="secondary-button" routerLink="/net-worth">{{
              'projection.addAccounts' | t
            }}</a>
          }
        } @else if (p.endsBeforeReference) {
          <p class="projection-empty">
            {{
              'projection.beforeReference'
                | t: { date: (p.referenceDate | date: 'd MMM yyyy') ?? '' }
            }}
          </p>
        } @else {
          <strong
            class="widget-value"
            [class.is-negative]="(p.projectedBalance ?? 0) < 0"
            [class.is-positive]="(p.projectedBalance ?? 0) > 0"
          >
            {{ p.projectedBalance | currency: 'EUR' : 'symbol' : '1.2-2' }}
          </strong>
          <span class="widget-footnote">
            {{
              'projection.fromBalance'
                | t
                  : {
                      amount: (p.startingBalance | currency: 'EUR' : 'symbol' : '1.2-2') ?? '',
                      date: (p.referenceDate | date: 'd MMM') ?? '',
                    }
            }}
            ·
            {{
              'projection.delta'
                | t: { amount: (delta() | currency: 'EUR' : 'symbol' : '1.2-2') ?? '' }
            }}
          </span>

          @if (!compact()) {
            <dl class="projection-breakdown">
              <div>
                <dt>{{ 'projection.starting' | t }}</dt>
                <dd>{{ p.startingBalance | currency: 'EUR' : 'symbol' : '1.2-2' }}</dd>
              </div>
              <div>
                <dt>{{ 'projection.recordedIncome' | t }}</dt>
                <dd class="is-positive">
                  + {{ p.recordedIncome | currency: 'EUR' : 'symbol' : '1.2-2' }}
                </dd>
              </div>
              <div>
                <dt>{{ 'projection.recordedExpenses' | t }}</dt>
                <dd class="is-negative">
                  − {{ p.recordedExpenses | currency: 'EUR' : 'symbol' : '1.2-2' }}
                </dd>
              </div>
              <div>
                <dt>{{ 'projection.pendingIncome' | t }}</dt>
                <dd class="is-positive">
                  + {{ p.pendingIncome | currency: 'EUR' : 'symbol' : '1.2-2' }}
                </dd>
              </div>
              <div>
                <dt>{{ 'projection.pendingExpenses' | t }}</dt>
                <dd class="is-negative">
                  − {{ p.pendingExpenses | currency: 'EUR' : 'symbol' : '1.2-2' }}
                </dd>
              </div>
              <div>
                <dt>{{ 'projection.openReceivables' | t }}</dt>
                <dd class="is-positive">
                  + {{ p.openReceivables | currency: 'EUR' : 'symbol' : '1.2-2' }}
                </dd>
              </div>
              @if (p.budgets.length) {
                <div>
                  <dt>{{ 'projection.budgetReserve' | t }}</dt>
                  <dd class="is-negative">
                    − {{ p.budgetReserve | currency: 'EUR' : 'symbol' : '1.2-2' }}
                  </dd>
                </div>
                @for (line of p.budgets; track line.budgetId) {
                  <div class="projection-subline">
                    <dt>
                      {{ line.name }}
                      <span class="projection-subline-detail">{{
                        'projection.budgetLine'
                          | t
                            : {
                                consumed:
                                  (line.consumed | currency: 'EUR' : 'symbol' : '1.0-0') ?? '',
                                budgeted:
                                  (line.budgeted | currency: 'EUR' : 'symbol' : '1.0-0') ?? '',
                              }
                      }}</span>
                    </dt>
                    <dd>{{ line.reserve | currency: 'EUR' : 'symbol' : '1.2-2' }}</dd>
                  </div>
                }
              }
              <div class="projection-total">
                <dt>{{ 'projection.projected' | t }}</dt>
                <dd>{{ p.projectedBalance | currency: 'EUR' : 'symbol' : '1.2-2' }}</dd>
              </div>
            </dl>
            <p class="field-hint">{{ 'projection.explain' | t }}</p>
            @if (!p.budgets.length) {
              <p class="field-hint">
                {{ 'projection.noBudgets' | t }}
                <a routerLink="/forecasts" [queryParams]="{ tab: 'budgets' }">{{
                  'projection.setBudgets' | t
                }}</a>
              </p>
            }
          }

          @if (mixedDates()) {
            <p class="field-hint projection-warning">
              {{
                'projection.mixedDates'
                  | t: { date: (p.oldestBalanceDate | date: 'd MMM yyyy') ?? '' }
              }}
            </p>
          }
          @if (compact() && p.budgetReserve > 0) {
            <span class="widget-footnote">{{
              'projection.budgetIncluded'
                | t: { amount: (p.budgetReserve | currency: 'EUR' : 'symbol' : '1.2-2') ?? '' }
            }}</span>
          }
          @if (p.exceedsForecastWindow) {
            <p class="field-hint projection-warning">{{ 'projection.beyondWindow' | t }}</p>
          }
        }
      } @else {
        <span class="skeleton-line tall" aria-hidden="true"></span>
      }
    </article>
  `,
})
export class BalanceProjectionCardComponent {
  readonly projection = input<BalanceProjection | null>(null);
  readonly loading = input(false);
  readonly error = input<string | null>(null);
  readonly compact = input(false);
  readonly titleKey = input<TranslationKey>('projection.title');

  readonly delta = computed(() => {
    const p = this.projection();
    return p?.projectedBalance == null ? 0 : p.projectedBalance - p.startingBalance;
  });

  readonly mixedDates = computed(() => {
    const p = this.projection();
    return !!p && !!p.oldestBalanceDate && p.oldestBalanceDate !== p.referenceDate;
  });
}
