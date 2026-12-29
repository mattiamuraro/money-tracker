import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { describe, it, expect, beforeEach, vi } from 'vitest';
import { ImportFacadeService } from './import-facade.service';
import { MoneyTrackerApiService } from '../../money-tracker-api.service';
import { NotificationService } from '../../shared/services/notification.service';
import { PaymentFacadeService } from '../payments/payment-facade.service';
import {
  TransactionImportPreview,
  TransactionImportRow,
  TransactionImportSheet,
  UnmatchedCategory,
} from './import.models';

const row = (overrides: Partial<TransactionImportRow>): TransactionImportRow => ({
  sheet: 'Movimenti',
  rowNumber: 2,
  type: 'expense',
  date: '2024-01-15',
  description: 'Groceries',
  amount: 10,
  category: 'Food',
  sourceCategory: null,
  isNewCategory: false,
  isOneShot: false,
  isCorrected: false,
  skipReason: null,
  status: 'valid',
  errors: [],
  ...overrides,
});

const sheet = (
  name: string,
  status: TransactionImportSheet['status'],
  rowCount = 1,
): TransactionImportSheet => ({ name, status, rowCount, problem: null });

const preview = (overrides: Partial<TransactionImportPreview> = {}): TransactionImportPreview => ({
  fileErrors: [],
  rows: [
    row({ rowNumber: 2 }),
    row({ rowNumber: 3, status: 'possibleDuplicate' }),
    row({ rowNumber: 4, status: 'alreadyImported' }),
  ],
  newCategories: [],
  unmatchedCategories: [],
  sheets: [sheet('Movimenti', 'included', 3)],
  totalRows: 3,
  validCount: 1,
  invalidCount: 0,
  alreadyImportedCount: 1,
  possibleDuplicateCount: 1,
  skippedCount: 0,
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
  const paymentFacade = {
    loadCategoriesOnly: vi.fn(),
    categories: signal([{ id: 'cat-food', name: 'Food', code: 'FOOD' }]),
  };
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

    expect(api.previewTransactionImport).toHaveBeenCalledWith(file, {});
    expect(service.importCount()).toBe(1);
    expect(service.canImport()).toBe(true);
  });

  it('flags workbooks with one sheet per month', async () => {
    api.previewTransactionImport.mockResolvedValue(
      preview({
        sheets: [sheet('Novembre 2026', 'included', 2), sheet('Dicembre 2026', 'included', 1)],
      }),
    );

    await service.selectFile(file);

    expect(service.isMultiSheet()).toBe(true);
  });

  describe('sheet selection', () => {
    const workbook = () =>
      preview({
        sheets: [
          sheet('Novembre 2026', 'included'),
          sheet('Dicembre 2026', 'included'),
          sheet('Proiezioni 2027', 'included'),
          sheet('Statistiche', 'noTransactions', 0),
        ],
      });

    beforeEach(async () => {
      api.previewTransactionImport.mockResolvedValue(workbook());
      await service.selectFile(file);
    });

    it('starts with every readable sheet selected and shows the list', () => {
      expect(api.previewTransactionImport).toHaveBeenCalledWith(file, {});
      expect(service.selectedSheets()).toEqual([
        'Novembre 2026',
        'Dicembre 2026',
        'Proiezioni 2027',
      ]);
      expect(service.readableSheets()).not.toContain('Statistiche');
      expect(service.showSheetPicker()).toBe(true);
    });

    it('re-analyses only the ticked sheets and imports the same selection', async () => {
      await service.toggleSheet('Proiezioni 2027', false);

      expect(api.previewTransactionImport).toHaveBeenLastCalledWith(file, {
        sheets: ['Novembre 2026', 'Dicembre 2026'],
      });

      api.importTransactions.mockResolvedValue({
        importedExpenses: 1,
        importedIncomes: 0,
        skippedAlreadyImported: 0,
        skippedPossibleDuplicates: 0,
        createdCategories: [],
      });
      await service.confirmImport();

      expect(api.importTransactions).toHaveBeenCalledWith(file, {
        sheets: ['Novembre 2026', 'Dicembre 2026'],
        includePossibleDuplicates: false,
      });
    });

    it('keeps the workbook order when a sheet is ticked again', async () => {
      await service.toggleSheet('Novembre 2026', false);
      await service.toggleSheet('Novembre 2026', true);

      expect(service.selectedSheets()).toEqual([
        'Novembre 2026',
        'Dicembre 2026',
        'Proiezioni 2027',
      ]);
    });

    it('asks to select a sheet and blocks the import when none is ticked', async () => {
      api.previewTransactionImport.mockClear();

      await service.selectNoSheets();

      expect(api.previewTransactionImport).not.toHaveBeenCalled();
      expect(service.noSheetSelected()).toBe(true);
      expect(service.canImport()).toBe(false);
      expect(service.importCount()).toBe(0);
    });
  });

  describe('category mapping', () => {
    const unmatched = (
      name: string,
      overrides: Partial<UnmatchedCategory> = {},
    ): UnmatchedCategory => ({
      name,
      rowCount: 2,
      suggestedCategoryId: null,
      suggestedCategoryName: null,
      mappedCategoryId: null,
      newCategoryName: name,
      ...overrides,
    });
    const withUnmatched = () =>
      preview({
        unmatchedCategories: [
          unmatched('Spesa', { suggestedCategoryId: 'cat-food', suggestedCategoryName: 'Food' }),
          unmatched('Pizza'),
          unmatched('Bar'),
        ],
      });

    beforeEach(async () => {
      api.previewTransactionImport.mockResolvedValue(withUnmatched());
      await service.selectFile(file);
      api.previewTransactionImport.mockClear();
    });

    it('maps several file categories to an existing one and refreshes the preview', async () => {
      service.toggleCategoryChecked('Pizza', true);
      service.toggleCategoryChecked('Bar', true);

      await service.mapCheckedCategories({ categoryId: 'cat-food' });

      expect(api.previewTransactionImport).toHaveBeenCalledWith(file, {
        sheets: ['Movimenti'],
        categoryMappings: [
          { source: 'Pizza', categoryId: 'cat-food' },
          { source: 'Bar', categoryId: 'cat-food' },
        ],
      });
      expect(service.checkedCategories()).toEqual([]);
    });

    it('creates one new category for the ticked names and sends it on import', async () => {
      service.checkAllCategories(true);
      expect(service.allCategoriesChecked()).toBe(true);

      await service.mapCheckedCategories({ newCategoryName: ' Svago ' });

      api.importTransactions.mockResolvedValue({
        importedExpenses: 1,
        importedIncomes: 0,
        skippedAlreadyImported: 0,
        skippedPossibleDuplicates: 0,
        createdCategories: ['Svago'],
      });
      await service.confirmImport();

      expect(api.importTransactions).toHaveBeenCalledWith(file, {
        sheets: ['Movimenti'],
        categoryMappings: [
          { source: 'Spesa', newCategoryName: 'Svago' },
          { source: 'Pizza', newCategoryName: 'Svago' },
          { source: 'Bar', newCategoryName: 'Svago' },
        ],
        includePossibleDuplicates: false,
      });
    });

    it('drops the mapping when the new name equals the file name', async () => {
      await service.mapCategories(['Pizza'], { categoryId: 'cat-food' });
      await service.mapCategories(['Pizza'], { newCategoryName: 'Pizza' });

      expect(service.categoryMappings()).toEqual({});
      expect(api.previewTransactionImport).toHaveBeenLastCalledWith(file, {
        sheets: ['Movimenti'],
      });
    });

    it('accepts every pending suggestion at once', async () => {
      expect(service.pendingSuggestions().map((c) => c.name)).toEqual(['Spesa']);

      await service.acceptAllSuggestions();

      expect(service.categoryMappings()).toEqual({ Spesa: { categoryId: 'cat-food' } });
    });

    it('exposes the existing categories as mapping targets', () => {
      expect(service.categories().map((c) => c.name)).toEqual(['Food']);
    });

    it('forgets mappings and ticks when the file is reset', async () => {
      service.toggleCategoryChecked('Bar', true);
      await service.mapCategories(['Pizza'], { categoryId: 'cat-food' });

      service.reset();

      expect(service.categoryMappings()).toEqual({});
      expect(service.checkedCategories()).toEqual([]);
    });
  });

  describe('row corrections', () => {
    const broken = row({ rowNumber: 3, status: 'invalid', date: null, errors: ['Invalid date.'] });

    beforeEach(async () => {
      api.previewTransactionImport.mockResolvedValue(
        preview({ invalidCount: 1, rows: [row({ rowNumber: 2 }), broken] }),
      );
      await service.selectFile(file);
    });

    it('sends the fixed values with the preview and closes the form', async () => {
      service.startEditing(broken);
      expect(service.isEditing(broken)).toBe(true);
      api.previewTransactionImport.mockResolvedValue(
        preview({
          invalidCount: 0,
          rows: [row({ rowNumber: 2 }), { ...broken, status: 'valid', isCorrected: true }],
        }),
      );

      await service.correctRow(broken, {
        type: 'expense',
        date: '2024-02-28',
        description: 'Groceries',
        amount: 10,
        category: 'Food',
        isOneShot: false,
      });

      expect(api.previewTransactionImport).toHaveBeenLastCalledWith(file, {
        sheets: ['Movimenti'],
        rowCorrections: [
          {
            sheet: 'Movimenti',
            rowNumber: 3,
            type: 'expense',
            date: '2024-02-28',
            description: 'Groceries',
            amount: 10,
            category: 'Food',
            isOneShot: false,
          },
        ],
      });
      expect(service.editingRow()).toBeNull();
      expect(service.canImport()).toBe(true);
      // No error left: the table goes back to every row.
      expect(service.filter()).toBe('all');
    });

    it('skips a row, restores it, and sends skips with the import', async () => {
      await service.skipRow(broken);
      expect(api.previewTransactionImport).toHaveBeenLastCalledWith(file, {
        sheets: ['Movimenti'],
        rowCorrections: [{ sheet: 'Movimenti', rowNumber: 3, skip: true }],
      });

      api.importTransactions.mockResolvedValue({
        importedExpenses: 1,
        importedIncomes: 0,
        skippedAlreadyImported: 0,
        skippedPossibleDuplicates: 0,
        skippedByUser: 1,
        createdCategories: [],
      });
      api.previewTransactionImport.mockResolvedValue(preview());
      await service.restoreRow(broken);
      expect(service.rowCorrections()).toEqual({});

      await service.skipRow(broken);
      await service.confirmImport();
      expect(api.importTransactions).toHaveBeenCalledWith(file, {
        sheets: ['Movimenti'],
        rowCorrections: [{ sheet: 'Movimenti', rowNumber: 3, skip: true }],
        includePossibleDuplicates: false,
      });
    });

    it('offers existing and file categories in the correction form', () => {
      expect(service.categorySuggestions()).toEqual(['Food']);
    });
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

    expect(api.importTransactions).toHaveBeenCalledWith(file, {
      sheets: ['Movimenti'],
      includePossibleDuplicates: false,
    });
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
