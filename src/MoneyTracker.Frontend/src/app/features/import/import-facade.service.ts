import { Injectable, computed, inject, signal } from '@angular/core';
import { MoneyTrackerApiService } from '../../money-tracker-api.service';
import { NotificationService } from '../../shared/services/notification.service';
import { getApiErrorMessage } from '../../shared/utils/api-error';
import { I18nService } from '../../i18n/i18n.service';
import { PaymentFacadeService } from '../payments/payment-facade.service';
import {
  CategoryMapping,
  CategoryMappingTarget,
  ImportOptions,
  ImportRowFilter,
  MAX_IMPORT_FILE_BYTES,
  TransactionImportPreview,
  TransactionImportResult,
  RowCorrection,
  RowCorrectionValues,
  TransactionImportRow,
} from './import.models';

/** Identifies a row of the workbook across previews (Excel forbids ":" in sheet names). */
export function importRowKey(row: { sheet: string; rowNumber: number }): string {
  return `${row.sheet}:${row.rowNumber}`;
}

/** Rows rendered at once; the counters above the table always cover the whole file. */
export const MAX_VISIBLE_IMPORT_ROWS = 200;

/**
 * State of the import page: chosen file → server preview → confirmed import.
 * Provided by the page, so leaving the page discards the selection.
 */
@Injectable()
export class ImportFacadeService {
  private readonly api = inject(MoneyTrackerApiService);
  private readonly notifications = inject(NotificationService);
  private readonly i18n = inject(I18nService);
  private readonly paymentFacade = inject(PaymentFacadeService);

  readonly file = signal<File | null>(null);
  readonly preview = signal<TransactionImportPreview | null>(null);
  readonly result = signal<TransactionImportResult | null>(null);
  readonly isAnalyzing = signal(false);
  readonly isImporting = signal(false);
  readonly isDownloadingTemplate = signal(false);
  readonly includePossibleDuplicates = signal(false);
  readonly filter = signal<ImportRowFilter>('all');
  /** Worksheets to import; starts from the readable ones reported by the first preview. */
  readonly selectedSheets = signal<string[]>([]);
  /** File category → chosen target; categories without an entry are created with their own name. */
  readonly categoryMappings = signal<Record<string, CategoryMappingTarget>>({});
  /** Rows fixed or skipped in the app, by importRowKey; sent with every preview and with the import. */
  readonly rowCorrections = signal<Record<string, RowCorrection>>({});
  /** Row whose correction form is open. */
  readonly editingRow = signal<string | null>(null);
  /** Unmatched categories ticked for a bulk assignment. */
  readonly checkedCategories = signal<string[]>([]);

  /** Existing categories, for the mapping drop-downs. */
  readonly categories = this.paymentFacade.categories;

  /** Guards against out-of-order responses when the selection changes quickly. */
  private previewRequest = 0;

  readonly fileErrors = computed(() => this.preview()?.fileErrors ?? []);

  /** A workbook with one tab per month: the table then shows which sheet each row comes from. */
  readonly isMultiSheet = computed(
    () => (this.preview()?.sheets ?? []).filter((s) => s.status === 'included').length > 1,
  );

  /** Sheets the user can tick: those with transaction columns. */
  readonly readableSheets = computed(() =>
    (this.preview()?.sheets ?? [])
      .filter((s) => s.status === 'included' || s.status === 'excluded')
      .map((s) => s.name),
  );

  /** The list is useful as soon as there is more than one sheet or something is left out. */
  readonly showSheetPicker = computed(() => {
    const sheets = this.preview()?.sheets ?? [];
    return sheets.length > 1 || sheets.some((s) => s.status !== 'included');
  });

  readonly noSheetSelected = computed(
    () => this.readableSheets().length > 0 && this.selectedSheets().length === 0,
  );

  /** Rows that the import would store with the current options. */
  readonly importCount = computed(() => {
    const preview = this.preview();
    if (!preview || preview.fileErrors.length || this.noSheetSelected()) return 0;
    return (
      preview.validCount + (this.includePossibleDuplicates() ? preview.possibleDuplicateCount : 0)
    );
  });

  readonly canImport = computed(() => {
    const preview = this.preview();
    return (
      !!preview &&
      !!this.file() &&
      preview.fileErrors.length === 0 &&
      !this.noSheetSelected() &&
      !this.isAnalyzing() &&
      preview.invalidCount === 0 &&
      this.importCount() > 0 &&
      !this.isImporting()
    );
  });

  readonly filteredRows = computed<TransactionImportRow[]>(() => {
    const rows = this.preview()?.rows ?? [];
    const filter = this.filter();
    return filter === 'all' ? rows : rows.filter((row) => row.status === filter);
  });

  readonly visibleRows = computed(() => this.filteredRows().slice(0, MAX_VISIBLE_IMPORT_ROWS));

  readonly unmatchedCategories = computed(() => this.preview()?.unmatchedCategories ?? []);

  /** Unmatched categories with a suggestion that is not applied yet. */
  readonly pendingSuggestions = computed(() =>
    this.unmatchedCategories().filter(
      (c) => c.suggestedCategoryId && c.mappedCategoryId !== c.suggestedCategoryId,
    ),
  );

  readonly allCategoriesChecked = computed(() => {
    const names = this.unmatchedCategories().map((c) => c.name);
    const checked = this.checkedCategories();
    return names.length > 0 && names.every((n) => checked.includes(n));
  });

  /** Names offered by the category field of a correction: existing categories, then file ones. */
  readonly categorySuggestions = computed(() => {
    const names = this.categories().map((c) => c.name);
    const known = new Set(names.map((n) => n.toLocaleLowerCase()));
    for (const unmatched of this.unmatchedCategories()) {
      if (!known.has(unmatched.name.toLocaleLowerCase())) names.push(unmatched.name);
    }
    return names;
  });

  isEditing(row: TransactionImportRow): boolean {
    return this.editingRow() === importRowKey(row);
  }

  startEditing(row: TransactionImportRow): void {
    this.editingRow.set(importRowKey(row));
  }

  cancelEditing(): void {
    this.editingRow.set(null);
  }

  /** Replaces the row's values with the typed ones and checks them again on the server. */
  async correctRow(row: TransactionImportRow, values: RowCorrectionValues): Promise<void> {
    await this.setCorrection(row, { ...values, sheet: row.sheet, rowNumber: row.rowNumber });
  }

  /** Leaves the row out of the import. */
  async skipRow(row: TransactionImportRow): Promise<void> {
    await this.setCorrection(row, { sheet: row.sheet, rowNumber: row.rowNumber, skip: true });
  }

  /** Goes back to the values of the file. */
  async restoreRow(row: TransactionImportRow): Promise<void> {
    await this.setCorrection(row, null);
  }

  private async setCorrection(
    row: TransactionImportRow,
    correction: RowCorrection | null,
  ): Promise<void> {
    const key = importRowKey(row);
    const next = { ...this.rowCorrections() };
    if (correction) next[key] = correction;
    else delete next[key];
    this.rowCorrections.set(next);
    this.editingRow.set(null);
    await this.analyze(this.sheetsForRequest(), false);
  }

  /** Loads the existing categories used as mapping targets. */
  async loadCategories(): Promise<void> {
    try {
      await this.paymentFacade.loadCategoriesOnly();
    } catch {
      // The drop-downs then only offer new categories; the preview still works.
    }
  }

  async downloadTemplate(): Promise<void> {
    this.isDownloadingTemplate.set(true);
    try {
      const blob = await this.api.downloadImportTemplate();
      saveBlob(blob, this.i18n.t('import.templateFileName'));
    } catch (error) {
      this.notifications.error(getApiErrorMessage(error, this.i18n.t('import.templateFailed')));
    } finally {
      this.isDownloadingTemplate.set(false);
    }
  }

  async selectFile(file: File | null): Promise<void> {
    this.reset();
    if (!file) return;

    if (file.size > MAX_IMPORT_FILE_BYTES) {
      this.notifications.error(this.i18n.t('import.fileTooLarge'));
      return;
    }

    this.file.set(file);
    const preview = await this.analyze(null);
    if (!preview) {
      this.file.set(null);
      return;
    }
    this.selectedSheets.set(
      preview.sheets.filter((s) => s.status === 'included').map((s) => s.name),
    );
  }

  isSheetSelected(name: string): boolean {
    return this.selectedSheets().includes(name);
  }

  async toggleSheet(name: string, selected: boolean): Promise<void> {
    const current = this.selectedSheets().filter((s) => s !== name);
    // Keep the workbook order, so requests and labels are stable.
    const next = selected
      ? this.readableSheets().filter((s) => s === name || current.includes(s))
      : current;
    await this.applySheetSelection(next);
  }

  async selectAllSheets(): Promise<void> {
    await this.applySheetSelection(this.readableSheets());
  }

  async selectNoSheets(): Promise<void> {
    await this.applySheetSelection([]);
  }

  private async applySheetSelection(sheets: string[]): Promise<void> {
    this.selectedSheets.set(sheets);
    // With nothing selected there is nothing to analyse: the page asks to pick a sheet.
    if (sheets.length > 0) await this.analyze(sheets);
  }

  isCategoryChecked(name: string): boolean {
    return this.checkedCategories().includes(name);
  }

  toggleCategoryChecked(name: string, checked: boolean): void {
    const others = this.checkedCategories().filter((n) => n !== name);
    this.checkedCategories.set(checked ? [...others, name] : others);
  }

  checkAllCategories(checked: boolean): void {
    this.checkedCategories.set(checked ? this.unmatchedCategories().map((c) => c.name) : []);
  }

  /**
   * Maps the given file categories to an existing category or to a new one;
   * `null` restores the default (a new category with the file name). Refreshes the preview.
   */
  async mapCategories(sources: string[], target: CategoryMappingTarget | null): Promise<void> {
    if (!sources.length) return;
    const next = { ...this.categoryMappings() };
    for (const source of sources) {
      const isDefault =
        !target || ('newCategoryName' in target && target.newCategoryName.trim() === source.trim());
      if (isDefault) {
        delete next[source];
      } else {
        next[source] =
          'newCategoryName' in target
            ? { newCategoryName: target.newCategoryName.trim() }
            : { categoryId: target.categoryId };
      }
    }
    this.categoryMappings.set(next);
    await this.analyze(this.sheetsForRequest(), false);
  }

  /** Applies the bulk choice to the ticked categories and clears the selection. */
  async mapCheckedCategories(target: CategoryMappingTarget): Promise<void> {
    const sources = this.checkedCategories();
    this.checkedCategories.set([]);
    await this.mapCategories(sources, target);
  }

  async acceptAllSuggestions(): Promise<void> {
    const pending = this.pendingSuggestions();
    if (!pending.length) return;
    const next = { ...this.categoryMappings() };
    for (const category of pending)
      next[category.name] = { categoryId: category.suggestedCategoryId! };
    this.categoryMappings.set(next);
    await this.analyze(this.sheetsForRequest(), false);
  }

  private mappingList(): CategoryMapping[] {
    return Object.entries(this.categoryMappings()).map(([source, target]) => ({
      source,
      ...target,
    }));
  }

  /** Everything the server needs besides the file. */
  private options(sheets: string[] | null): ImportOptions {
    const categoryMappings = this.mappingList();
    const rowCorrections = Object.values(this.rowCorrections());
    return {
      ...(sheets?.length ? { sheets } : {}),
      ...(categoryMappings.length ? { categoryMappings } : {}),
      ...(rowCorrections.length ? { rowCorrections } : {}),
    };
  }

  /** null until a selection exists, so that the first preview covers every sheet. */
  private sheetsForRequest(): string[] | null {
    const sheets = this.selectedSheets();
    return sheets.length ? sheets : null;
  }

  /**
   * Asks the server for a preview of the current file; returns null on failure.
   * `resetFilter` starts from the rows with errors; edits on the same file keep the chosen filter.
   */
  private async analyze(
    sheets: string[] | null,
    resetFilter = true,
  ): Promise<TransactionImportPreview | null> {
    const file = this.file();
    if (!file) return null;

    const request = ++this.previewRequest;
    this.isAnalyzing.set(true);
    try {
      const preview = await this.api.previewTransactionImport(file, this.options(sheets));
      if (request !== this.previewRequest) return null;
      this.preview.set(preview);
      // Start from the rows that need attention; once none is left in the chosen filter, show everything.
      if (resetFilter || rowsForFilter(preview, this.filter()) === 0) {
        this.filter.set(preview.invalidCount > 0 ? 'invalid' : 'all');
      }
      // Drop ticks of categories that are no longer listed (e.g. their sheet was excluded).
      const listed = new Set(preview.unmatchedCategories.map((c) => c.name));
      this.checkedCategories.update((names) => names.filter((n) => listed.has(n)));
      return preview;
    } catch (error) {
      if (request === this.previewRequest) {
        this.notifications.error(getApiErrorMessage(error, this.i18n.t('import.previewFailed')));
      }
      return null;
    } finally {
      if (request === this.previewRequest) this.isAnalyzing.set(false);
    }
  }

  async confirmImport(): Promise<void> {
    const file = this.file();
    if (!file || !this.canImport()) return;

    this.isImporting.set(true);
    try {
      const result = await this.api.importTransactions(file, {
        ...this.options(this.selectedSheets()),
        includePossibleDuplicates: this.includePossibleDuplicates(),
      });
      this.reset();
      this.result.set(result);
      if (result.createdCategories.length) {
        await this.paymentFacade.loadCategoriesOnly(true);
      }
    } catch (error) {
      this.notifications.error(getApiErrorMessage(error, this.i18n.t('import.importFailed')));
    } finally {
      this.isImporting.set(false);
    }
  }

  setFilter(filter: ImportRowFilter): void {
    this.filter.set(filter);
  }

  setIncludePossibleDuplicates(value: boolean): void {
    this.includePossibleDuplicates.set(value);
  }

  reset(): void {
    this.file.set(null);
    this.preview.set(null);
    this.result.set(null);
    this.includePossibleDuplicates.set(false);
    this.filter.set('all');
    this.selectedSheets.set([]);
    this.categoryMappings.set({});
    this.checkedCategories.set([]);
    this.rowCorrections.set({});
    this.editingRow.set(null);
    this.previewRequest++;
    this.isAnalyzing.set(false);
  }
}

/** Rows of the preview shown by a filter. */
export function rowsForFilter(preview: TransactionImportPreview, filter: ImportRowFilter): number {
  switch (filter) {
    case 'invalid':
      return preview.invalidCount;
    case 'possibleDuplicate':
      return preview.possibleDuplicateCount;
    case 'alreadyImported':
      return preview.alreadyImportedCount;
    case 'skipped':
      return preview.skippedCount;
    default:
      return preview.totalRows;
  }
}

function saveBlob(blob: Blob, fileName: string): void {
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = fileName;
  document.body.appendChild(link);
  link.click();
  link.remove();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}
