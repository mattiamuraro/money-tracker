import { TestBed } from '@angular/core/testing';
import { describe, it, expect, beforeEach, vi } from 'vitest';
import { MoneyTrackerApiService } from '../../../money-tracker-api.service';
import { ConfirmationDialogService } from '../../../shared/services/confirmation-dialog.service';
import { PaymentCategory } from '../../payments/payment.models';
import { Budget } from './budget.models';
import { BudgetFacadeService } from './budget-facade.service';

const category = (id: string): PaymentCategory => ({
  id,
  name: id,
  code: id.slice(0, 3).toUpperCase(),
  createdAt: '',
  createdBy: '',
  modifiedAt: '',
  modifiedBy: '',
});

const budget = (id: string, extra: Partial<Budget>): Budget => ({
  id,
  name: id,
  monthlyAmount: 0,
  categories: [],
  month: '2026-12-01',
  spent: 0,
  planned: 0,
  remaining: 0,
  ...extra,
});

describe('BudgetFacadeService', () => {
  let service: BudgetFacadeService;
  const apiStub = {
    getBudgets: vi.fn(async () => [
      budget('Food', {
        monthlyAmount: 500,
        categories: [{ id: 'Food', name: 'Food' }],
        spent: 300,
        planned: 50,
        remaining: 150,
      }),
      budget('Generic', {
        monthlyAmount: 900,
        categories: [
          { id: 'Home', name: 'Home' },
          { id: 'Misc', name: 'Misc' },
        ],
        spent: 1000,
        remaining: -100,
      }),
    ]),
    getCategories: vi.fn(async () => ['Misc', 'Food', 'Home', 'Tech'].map((id) => category(id))),
    createBudget: vi.fn(async () => 'new-id'),
  };

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        { provide: MoneyTrackerApiService, useValue: apiStub },
        { provide: ConfirmationDialogService, useValue: { show: vi.fn(async () => true) } },
      ],
    });
    service = TestBed.inject(BudgetFacadeService);
    await service.load();
  });

  it('sums the budgets and counts only the positive remainder as still expected', () => {
    expect(service.totalBudget()).toBe(1400);
    expect(service.totalSpent()).toBe(1300);
    expect(service.totalReserve()).toBe(150);
    expect(service.overBudget().map((b) => b.id)).toEqual(['Generic']);
    expect(service.usage(service.budgets()[1])).toBe(111);
  });

  it('marks the categories taken by other budgets and frees the ones of the edited budget', () => {
    expect(service.categoryOptions().map((o) => [o.id, o.takenBy])).toEqual([
      ['Food', 'Food'],
      ['Home', 'Generic'],
      ['Misc', 'Generic'],
      ['Tech', null],
    ]);

    service.startEdit(service.budgets()[1]);

    const options = service.categoryOptions();
    expect(options.find((o) => o.id === 'Home')).toMatchObject({ takenBy: null, selected: true });
    expect(options.find((o) => o.id === 'Food')?.takenBy).toBe('Food');
  });

  it('lists the categories outside every budget', () => {
    expect(service.unassignedCategories().map((c) => c.id)).toEqual(['Tech']);
  });

  it('toggles categories and does not submit a budget without them', async () => {
    service.updateForm({ name: 'Tech', monthlyAmount: 100 });
    await service.submit();
    expect(apiStub.createBudget).not.toHaveBeenCalled();

    service.toggleCategory('Tech');
    service.toggleCategory('Misc');
    service.toggleCategory('Misc');
    expect(service.form().categoryIds).toEqual(['Tech']);

    await service.submit();
    expect(apiStub.createBudget).toHaveBeenCalledWith({
      name: 'Tech',
      monthlyAmount: 100,
      categoryIds: ['Tech'],
    });
  });
});
