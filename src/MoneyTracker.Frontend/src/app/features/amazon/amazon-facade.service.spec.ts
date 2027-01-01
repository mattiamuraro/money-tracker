import { TestBed } from '@angular/core/testing';
import { describe, it, expect, beforeEach, vi } from 'vitest';
import { MoneyTrackerApiService } from '../../money-tracker-api.service';
import { NotificationService } from '../../shared/services/notification.service';
import { PaymentFacadeService } from '../payments/payment-facade.service';
import { AmazonFacadeService } from './amazon-facade.service';
import { AmazonCardPayment, AmazonCharge, AmazonReconciliation } from './amazon.models';

const charge = (id: string, amount: number, date: string, extra: Partial<AmazonCharge> = {}) =>
  ({
    id,
    orderNumber: `402-000000${id.length}-000000${id.length}`,
    chargeDate: date,
    amount,
    paymentMethod: 'Visa ****1234',
    items: [{ title: `Product ${id}`, quantity: 1, price: amount }],
    suggestedCategoryId: null,
    ...extra,
  }) as AmazonCharge;

const payment = (id: string, amount: number, date: string): AmazonCardPayment => ({
  id,
  description: `AMAZON ${id}`,
  date,
  amount,
  paymentCategoryId: 'generic',
  category: 'Generic',
});

const reconciliation = (): AmazonReconciliation => ({
  charges: [
    charge('c1', 23.4, '2026-12-03', { suggestedCategoryId: 'tech' }),
    charge('c2', 15, '2026-12-04'),
    charge('c3', 9.99, '2026-12-05'),
  ],
  payments: [
    payment('p1', 23.4, '2026-12-05'),
    payment('p2', 15, '2026-12-06'),
    payment('p3', 70, '2026-12-07'),
  ],
  matches: [
    { chargeId: 'c1', paymentId: 'p1', isUncertain: false },
    { chargeId: 'c2', paymentId: 'p2', isUncertain: true },
  ],
});

describe('AmazonFacadeService', () => {
  let service: AmazonFacadeService;
  let api: Record<string, ReturnType<typeof vi.fn>>;
  let notifications: { success: ReturnType<typeof vi.fn>; error: ReturnType<typeof vi.fn> };
  let paymentFacade: { loadAll: ReturnType<typeof vi.fn> };

  beforeEach(async () => {
    api = {
      getAmazonReconciliation: vi.fn(async () => reconciliation()),
      getCategories: vi.fn(async () => [
        { id: 'tech', name: 'Tech' },
        { id: 'home', name: 'Home' },
        { id: 'generic', name: 'Generic' },
      ]),
      importAmazonExport: vi.fn(async () => ({
        imported: 3,
        alreadyPresent: 1,
        refundsSkipped: 0,
        pending: 3,
      })),
      applyAmazonReconciliation: vi.fn(async () => ({
        linked: 2,
        categoriesChanged: 1,
        ignored: 1,
        undo: { payments: [], linkedChargeIds: [], ignoredChargeIds: [] },
      })),
      undoAmazonReconciliation: vi.fn(async () => undefined),
    };
    notifications = { success: vi.fn(), error: vi.fn() };
    paymentFacade = { loadAll: vi.fn(async () => undefined) };
    TestBed.configureTestingModule({
      providers: [
        { provide: MoneyTrackerApiService, useValue: api },
        { provide: NotificationService, useValue: notifications },
        { provide: PaymentFacadeService, useValue: paymentFacade },
      ],
    });
    service = TestBed.inject(AmazonFacadeService);
    await service.load();
  });

  it('starts from the proposed pairs and their suggested categories', () => {
    const rows = service.rows();
    expect(rows.map((r) => [r.payment.id, r.charge?.id ?? null, r.kind])).toEqual([
      ['p1', 'c1', 'auto'],
      ['p2', 'c2', 'uncertain'],
      ['p3', null, null],
    ]);
    expect(service.unpairedCharges().map((c) => c.id)).toEqual(['c3']);
    expect(service.categoryFor('p1')).toBe('tech');
    expect(service.summary()).toEqual({
      paired: 2,
      toCheck: 1,
      paymentsWithoutCharge: 1,
      chargesWithoutPayment: 1,
      ignored: 0,
    });
  });

  it('moves a charge to the payment it is paired with by hand, with its suggestion', () => {
    service.pair('p3', 'c1');

    expect(service.pairs().get('p3')).toEqual({ chargeId: 'c1', kind: 'manual' });
    expect(service.pairs().has('p1')).toBe(false);
    expect(service.categoryFor('p1')).toBe('');
    expect(service.categoryFor('p3')).toBe('tech');
    expect(service.rows().find((r) => r.payment.id === 'p3')?.amountDiffers).toBe(true);
  });

  it('lists the paired charge first, then the closest amounts', () => {
    expect(service.candidatesFor(service.payments()[0]).map((c) => c.id)).toEqual(['c1', 'c3']);
    expect(service.candidatesFor(service.payments()[2]).map((c) => c.id)).toEqual(['c3']);
  });

  it('confirming an uncertain pair makes it manual', () => {
    service.confirmPair('p2');
    expect(service.pairs().get('p2')?.kind).toBe('manual');
    expect(service.summary().toCheck).toBe(0);
  });

  it('saves only what changes and offers to undo', async () => {
    service.ignore('c3');
    service.setCategory('p3', 'home');
    service.setCategory('p2', 'generic');

    const expected = [
      { paymentId: 'p1', chargeId: 'c1', categoryId: 'tech' },
      { paymentId: 'p2', chargeId: 'c2', categoryId: null },
      { paymentId: 'p3', chargeId: null, categoryId: 'home' },
    ];
    expect(service.assignments()).toEqual(expected);

    await service.save();

    expect(api['applyAmazonReconciliation']).toHaveBeenCalledWith({
      assignments: expected,
      ignoredChargeIds: ['c3'],
      updateDescriptions: true,
    });
    expect(service.step()).toBe(1);
    expect(paymentFacade.loadAll).toHaveBeenCalled();
    const [, , action] = notifications.success.mock.calls[0];
    await action.run();
    expect(api['undoAmazonReconciliation']).toHaveBeenCalled();
  });

  it('rejects pasted text that is not a bookmarklet export, without calling the API', async () => {
    expect(await service.importText('hello')).toBe(false);
    expect(service.pasteError()).not.toBeNull();
    expect(api['importAmazonExport']).not.toHaveBeenCalled();
  });

  it('imports a bookmarklet export and reloads', async () => {
    const text = JSON.stringify({
      version: 1,
      orders: [{ orderNumber: '402-1111111-1111111', items: [{ title: 'Cavo' }] }],
      charges: [{ orderNumber: '402-1111111-1111111', date: '2026-12-03', amount: 23.4 }],
    });

    expect(await service.importText(text)).toBe(true);
    expect(service.importResult()?.imported).toBe(3);
    expect(api['getAmazonReconciliation']).toHaveBeenCalledTimes(2);
  });
});
