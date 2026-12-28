import { TestBed } from '@angular/core/testing';
import { describe, it, expect, beforeEach, vi } from 'vitest';
import { ImportFacadeService } from './import-facade.service';
import { MoneyTrackerApiService } from '../../money-tracker-api.service';
import { NotificationService } from '../../shared/services/notification.service';
import { PaymentFacadeService } from '../payments/payment-facade.service';
import { TransactionImportPreview, TransactionImportRow } from './import.models';

const row = (overrides: Partial<TransactionImportRow>): TransactionImportRow => ({
  sheet: 'Movimenti',
  rowNumber: 2,
  type: 'expense',
  date: '2024-01-15',
  description: 'Groceries',
  amount: 10,
  category: 'Food',
  isNewCategory: false,
  isOneShot: false,
  status: 'valid',
  errors: [],
  ...overrides,
});

const preview = (overrides: Partial<TransactionImportPreview> = {}): TransactionImportPreview => ({
  fileErrors: [],
  rows: [
    row({ rowNumber: 2 }),
    row({ rowNumber: 3, status: 'possibleDuplicate' }),
    row({ rowNumber: 4, status: 'alreadyImported' }),
  ],
  newCategories: [],
  sheets: [{ name: 'Movimenti', rowCount: 3 }],
  skippedSheets: [],
  totalRows: 3,
  validCount: 1,
  invalidCount: 0,
  alreadyImportedCount: 1,
  possibleDuplicateCount: 1,
  expenseCount: 1,
  incomeCount: 0,
  expenseTotal: 10,
  incomeTotal: 0,
  fromDate: '2024-01-15',
  toDate: '2024-01-15',
  ...overrides,
});

describe('ImportFacadeService', () => {
  let service: ImportFacadeService;
  const api = {
    previewTransactionImport: vi.fn(),
    importTransactions: vi.fn(),
    downloadImportTemplate: vi.fn(),
  };
  const notifications = { error: vi.fn() };
  const paymentFacade = { loadCategoriesOnly: vi.fn() };
  const file = new File(['x'], 'history.xlsx');

  beforeEach(() => {
    vi.clearAllMocks();
    TestBed.configureTestingModule({
      providers: [
        ImportFacadeService,
        { provide: MoneyTrackerApiService, useValue: api },
        { provide: NotificationService, useValue: notifications },
        { provide: PaymentFacadeService, useValue: paymentFacade },
      ],
    });
    service = TestBed.inject(ImportFacadeService);
  });

  it('previews the selected file and allows importing the valid rows', async () => {
    api.previewTransactionImport.mockResolvedValue(preview());

    await service.selectFile(file);

    expect(api.previewTransactionImport).toHaveBeenCalledWith(file);
    expect(service.importCount()).toBe(1);
    expect(service.canImport()).toBe(true);
  });

  it('flags workbooks with one sheet per month', async () => {
    api.previewTransactionImport.mockResolvedValue(
      preview({
        sheets: [
          { name: 'Novembre 2026', rowCount: 2 },
          { name: 'Dicembre 2026', rowCount: 1 },
        ],
      }),
    );

    await service.selectFile(file);

    expect(service.isMultiSheet()).toBe(true);
  });

  it('counts possible duplicates only when the user includes them', async () => {
    api.previewTransactionImport.mockResolvedValue(preview());
    await service.selectFile(file);

    service.setIncludePossibleDuplicates(true);

    expect(service.importCount()).toBe(2);
  });

  it('blocks the import while any row is invalid and starts from the errors', async () => {
    api.previewTransactionImport.mockResolvedValue(
      preview({
        invalidCount: 1,
        rows: [row({ rowNumber: 2 }), row({ rowNumber: 3, status: 'invalid', errors: ['bad'] })],
      }),
    );

    await service.selectFile(file);

    expect(service.canImport()).toBe(false);
    expect(service.filter()).toBe('invalid');
    expect(service.visibleRows().map((r) => r.rowNumber)).toEqual([3]);
  });

  it('blocks the import when the file itself is not valid', async () => {
    api.previewTransactionImport.mockResolvedValue(
      preview({ fileErrors: ['Missing columns'], rows: [], validCount: 0 }),
    );

    await service.selectFile(file);

    expect(service.fileErrors()).toEqual(['Missing columns']);
    expect(service.canImport()).toBe(false);
  });

  it('rejects files larger than 5 MB without calling the server', async () => {
    const big = new File([new Uint8Array(5 * 1024 * 1024 + 1)], 'big.xlsx');

    await service.selectFile(big);

    expect(api.previewTransactionImport).not.toHaveBeenCalled();
    expect(notifications.error).toHaveBeenCalled();
    expect(service.file()).toBeNull();
  });

  it('imports, shows the result and reloads categories when some were created', async () => {
    api.previewTransactionImport.mockResolvedValue(preview());
    api.importTransactions.mockResolvedValue({
      importedExpenses: 1,
      importedIncomes: 0,
      skippedAlreadyImported: 1,
      skippedPossibleDuplicates: 1,
      createdCategories: ['Food'],
    });
    await service.selectFile(file);

    await service.confirmImport();

    expect(api.importTransactions).toHaveBeenCalledWith(file, false);
    expect(service.result()?.importedExpenses).toBe(1);
    expect(service.preview()).toBeNull();
    expect(paymentFacade.loadCategoriesOnly).toHaveBeenCalledWith(true);
  });

  it('keeps the preview when the import fails', async () => {
    api.previewTransactionImport.mockResolvedValue(preview());
    api.importTransactions.mockRejectedValue(new Error('boom'));
    await service.selectFile(file);

    await service.confirmImport();

    expect(notifications.error).toHaveBeenCalledWith('boom');
    expect(service.preview()).not.toBeNull();
    expect(service.isImporting()).toBe(false);
  });
});
