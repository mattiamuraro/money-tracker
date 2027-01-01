import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { describe, it, expect, beforeEach, vi } from 'vitest';
import { MoneyTrackerApiService } from '../../money-tracker-api.service';
import { ConfirmationDialogService } from '../../shared/services/confirmation-dialog.service';
import { AccountFacadeService } from './account-facade.service';
import { ProjectionBenchmark } from './account.models';
import {
  ProjectionBenchmarkFacadeService,
  benchmarkTargetYear,
} from './projection-benchmark-facade.service';

const benchmark = (year: number, projectedBalance = 1000): ProjectionBenchmark => ({
  year,
  targetDate: `${year}-12-31`,
  savedOn: `${year}-01-02`,
  referenceDate: `${year}-01-02`,
  startingBalance: 0,
  openReceivables: 0,
  investments: 0,
  investmentValuation: 'market',
  recordedIncome: 0,
  recordedExpenses: 0,
  pendingIncome: 0,
  pendingExpenses: 0,
  budgetReserve: 0,
  projectedBalance,
});

describe('benchmarkTargetYear', () => {
  it('is the current year, or the next one in December', () => {
    expect(benchmarkTargetYear(new Date(2027, 0, 2))).toBe(2027);
    expect(benchmarkTargetYear(new Date(2027, 10, 30))).toBe(2027);
    expect(benchmarkTargetYear(new Date(2027, 11, 1))).toBe(2028);
  });
});

describe('ProjectionBenchmarkFacadeService', () => {
  let service: ProjectionBenchmarkFacadeService;
  const horizonDate = signal('2027-12-31');
  const accountsStub = {
    horizonDate,
    valuation: signal('invested'),
    setHorizon: vi.fn(),
  };
  const confirm = vi.fn(async () => true);
  const apiStub = {
    getProjectionBenchmarks: vi.fn(async () => [benchmark(2027, 5000), benchmark(2026)]),
    saveProjectionBenchmark: vi.fn(async () => benchmark(2027, 7000)),
    deleteProjectionBenchmark: vi.fn(async () => undefined),
  };

  beforeEach(async () => {
    vi.clearAllMocks();
    TestBed.configureTestingModule({
      providers: [
        { provide: MoneyTrackerApiService, useValue: apiStub },
        { provide: ConfirmationDialogService, useValue: { show: confirm } },
        { provide: AccountFacadeService, useValue: accountsStub },
      ],
    });
    service = TestBed.inject(ProjectionBenchmarkFacadeService);
    service.targetYear.set(2027);
    await service.load();
  });

  it('pairs the horizon projection with the target ending on the same day', () => {
    expect(service.horizonBenchmark()?.year).toBe(2027);
    horizonDate.set('2027-06-30');
    expect(service.horizonBenchmark()).toBeNull();
    horizonDate.set('2027-12-31');
  });

  it('asks before replacing the target and saves it with the chosen valuation', async () => {
    await service.save();

    expect(confirm).toHaveBeenCalledOnce();
    expect(apiStub.saveProjectionBenchmark).toHaveBeenCalledWith('invested');
    expect(service.currentTarget()?.projectedBalance).toBe(7000);
    expect(service.benchmarks().map((b) => b.year)).toEqual([2027, 2026]);
  });

  it('keeps the target when the replacement is not confirmed', async () => {
    confirm.mockResolvedValueOnce(false);

    await service.save();

    expect(apiStub.saveProjectionBenchmark).not.toHaveBeenCalled();
    expect(service.currentTarget()?.projectedBalance).toBe(5000);
  });

  it('deletes a target after confirmation', async () => {
    await service.delete(benchmark(2026));

    expect(apiStub.deleteProjectionBenchmark).toHaveBeenCalledWith(2026);
    expect(service.benchmarks().map((b) => b.year)).toEqual([2027]);
  });
});
