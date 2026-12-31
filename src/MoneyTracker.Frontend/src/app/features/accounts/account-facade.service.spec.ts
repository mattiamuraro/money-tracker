import { TestBed } from '@angular/core/testing';
import { describe, it, expect, beforeEach, vi } from 'vitest';
import { MoneyTrackerApiService } from '../../money-tracker-api.service';
import { ConfirmationDialogService } from '../../shared/services/confirmation-dialog.service';
import { ReceivableFacadeService } from '../receivables/receivable-facade.service';
import { Account, AccountType, AccountTypeCode, BalanceProjection } from './account.models';
import { AccountFacadeService, horizonEndDate } from './account-facade.service';

const type = (id: string, code: AccountTypeCode): AccountType => ({
  id,
  name: code,
  code,
  isLiability: code === 'CARD',
  allowsNegativeBalance: code === 'CHK',
  isInvestment: code === 'INV',
});

const account = (
  code: AccountTypeCode,
  balance: number,
  extra: Partial<Account> = {},
): Account => ({
  id: `${code}-${balance}`,
  name: code,
  accountTypeId: code,
  accountTypeCode: code,
  balance,
  balanceDate: '2026-12-30',
  isLiability: code === 'CARD',
  ...extra,
});

describe('AccountFacadeService', () => {
  let service: AccountFacadeService;
  const apiStub = {
    getAccountTypes: vi.fn(async () => [
      type('CHK', 'CHK'),
      type('CARD', 'CARD'),
      type('CASH', 'CASH'),
      type('INV', 'INV'),
    ]),
    getAccounts: vi.fn(async () => [
      account('CHK', 2000),
      account('CASH', 100),
      account('CARD', 300),
      account('INV', 11000, { investedAmount: 10000 }),
    ]),
    getBalanceProjection: vi.fn(async () => ({}) as BalanceProjection),
    getBalanceProjectionAt: vi.fn(async () => ({}) as BalanceProjection),
  };

  beforeEach(async () => {
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [
        { provide: MoneyTrackerApiService, useValue: apiStub },
        { provide: ConfirmationDialogService, useValue: { show: vi.fn(async () => true) } },
        { provide: ReceivableFacadeService, useValue: { openTotal: () => 50 } },
      ],
    });
    service = TestBed.inject(AccountFacadeService);
    await service.load();
  });

  it('computes cash, card debt, receivables and net worth at market value by default', () => {
    expect(service.liquidity()).toBe(2100);
    expect(service.cardDebt()).toBe(300);
    expect(service.receivables()).toBe(50);
    expect(service.valuation()).toBe('market');
    expect(service.investments()).toBe(11000);
    expect(service.investmentGain()).toBe(1000);
    expect(service.netWorth()).toBe(2100 - 300 + 50 + 11000);
  });

  it('switches investments to the invested amount and remembers the choice', () => {
    service.setValuation('invested');

    expect(service.investments()).toBe(10000);
    expect(service.netWorth()).toBe(2100 - 300 + 50 + 10000);
    expect(localStorage.getItem('mt.investmentValuation')).toBe('invested');
  });

  it('reloads the loaded projections with the chosen valuation', async () => {
    await service.loadProjection('2026-12');
    await service.loadHorizonProjection();
    apiStub.getBalanceProjection.mockClear();
    apiStub.getBalanceProjectionAt.mockClear();

    service.setValuation('invested');

    expect(apiStub.getBalanceProjection).toHaveBeenCalledWith('2026-12', 'invested');
    expect(apiStub.getBalanceProjectionAt).toHaveBeenCalledWith(service.horizonDate(), 'invested');
  });

  it('clears the invested amount when switching to a non-investment type', () => {
    service.applyTypeDefaults('INV');
    service.updateForm({ investedAmount: 500 });
    service.applyTypeDefaults('INV');
    expect(service.form().investedAmount).toBe(500);

    service.applyTypeDefaults('CHK');
    expect(service.form().investedAmount).toBeNull();
  });

  it('computes horizon end dates relative to today', () => {
    const today = new Date(2026, 4, 15);
    const at = (preset: Parameters<typeof horizonEndDate>[0]['preset'], customDate = '') =>
      horizonEndDate({ preset, customDate }, today);

    expect(at('yearEnd')).toBe('2026-12-31');
    expect(at('months6')).toBe('2026-11-30');
    expect(at('months12')).toBe('2027-05-31');
    expect(at('nextYearEnd')).toBe('2027-12-31');
    expect(at('custom', '2028-03-15')).toBe('2028-03-15');
  });
});
