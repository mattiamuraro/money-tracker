import { TestBed } from '@angular/core/testing';
import { describe, it, expect, beforeEach, vi } from 'vitest';
import { MoneyTrackerApiService } from '../../money-tracker-api.service';
import { ConfirmationDialogService } from '../../shared/services/confirmation-dialog.service';
import { Receivable } from './receivable.models';
import { ReceivableFacadeService } from './receivable-facade.service';

const offset = (days: number) => {
  const now = new Date();
  const date = new Date(now.getFullYear(), now.getMonth(), now.getDate() + days);
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;
};
const endOfMonth = () => {
  const now = new Date();
  const date = new Date(now.getFullYear(), now.getMonth() + 1, 0);
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;
};

const receivable = (id: string, amount: number, extra: Partial<Receivable> = {}): Receivable => ({
  id,
  description: id,
  counterparty: 'Someone',
  amount,
  startDate: offset(-60),
  expectedCloseDate: null,
  closedDate: null,
  ...extra,
});

describe('ReceivableFacadeService', () => {
  let service: ReceivableFacadeService;
  const apiStub = {
    getReceivables: vi.fn(async () => [
      receivable('overdue', 100, { expectedCloseDate: offset(-1) }),
      receivable('due', 200, { expectedCloseDate: endOfMonth() }),
      receivable('later', 400, { expectedCloseDate: offset(400) }),
      receivable('unknown', 800),
      receivable('collected', 1600, { expectedCloseDate: offset(-5), closedDate: offset(-2) }),
    ]),
  };

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        { provide: MoneyTrackerApiService, useValue: apiStub },
        { provide: ConfirmationDialogService, useValue: { show: vi.fn(async () => true) } },
      ],
    });
    service = TestBed.inject(ReceivableFacadeService);
    await service.load();
  });

  it('splits open and collected receivables', () => {
    expect(service.open().map((r) => r.id)).toEqual(['overdue', 'due', 'later', 'unknown']);
    expect(service.closed().map((r) => r.id)).toEqual(['collected']);
    expect(service.openTotal()).toBe(1500);
  });

  it('computes overdue and due-this-month totals on open receivables only', () => {
    expect(service.overdueTotal()).toBe(100);
    expect(service.dueThisMonthTotal()).toBe(200);
    expect(service.isOverdue(service.closed()[0])).toBe(false);
  });
});
