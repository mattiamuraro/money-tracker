import {
  ChangeDetectionStrategy,
  Component,
  OnInit,
  effect,
  inject,
  output,
  signal,
} from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { TranslatePipe, TranslatePluralPipe } from '../../i18n/translate.pipe';
import { TranslationKey } from '../../i18n/translations/en';
import {
  ImportFacadeService,
  MAX_VISIBLE_IMPORT_ROWS,
  importRowKey,
  rowsForFilter,
} from './import-facade.service';
import {
  ImportRowFilter,
  ImportRowStatus,
  TransactionImportRow,
  TransactionImportSheet,
  UnmatchedCategory,
  XLSX_CONTENT_TYPE,
} from './import.models';

/** Drop-down values of a category mapping: keep the file name, rename it, or an existing id. */
const SAME_NAME = 'same';
const CUSTOM_NAME = 'custom';
const EXISTING_PREFIX = 'cat:';

const STATUS_LABELS: Record<ImportRowStatus, TranslationKey> = {
  valid: 'import.statusValid',
  invalid: 'import.statusInvalid',
  possibleDuplicate: 'import.statusPossibleDuplicate',
  alreadyImported: 'import.statusAlreadyImported',
  skipped: 'import.statusSkipped',
};

const STATUS_CLASSES: Record<ImportRowStatus, string> = {
  valid: 'status-linked',
  invalid: 'status-error',
  possibleDuplicate: 'status-overdue',
  alreadyImported: '',
  skipped: '',
};

/** Excel import of past transactions: a tab of the transactions page (`/transactions?tab=import`). */
@Component({
  selector: 'app-transaction-import',
  templateUrl: './import-page.component.html',
  styleUrl: './import-page.component.css',
  standalone: true,
  imports: [CurrencyPipe, DatePipe, TranslatePipe, TranslatePluralPipe],
  providers: [ImportFacadeService],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ImportPageComponent implements OnInit {
  readonly facade = inject(ImportFacadeService);
  /** Emitted once an import is saved, so the host can reload the month's transactions. */
  readonly imported = output<void>();
  /** "Show payments" after an import: the host switches to the payments tab. */
  readonly viewTransactions = output<void>();
  readonly acceptedTypes = `.xlsx,${XLSX_CONTENT_TYPE}`;
  readonly maxVisibleRows = MAX_VISIBLE_IMPORT_ROWS;
  readonly sameName = SAME_NAME;
  readonly customName = CUSTOM_NAME;
  readonly existingPrefix = EXISTING_PREFIX;

  /** Categories whose "new name" input is open before a name is typed. */
  private readonly customOpen = signal<string[]>([]);
  /** Bulk bar: target category id, or CUSTOM_NAME to create a new one. */
  readonly bulkTarget = signal('');
  readonly bulkName = signal('');

  readonly filters: { value: ImportRowFilter; label: TranslationKey }[] = [
    { value: 'all', label: 'import.filterAll' },
    { value: 'invalid', label: 'import.filterErrors' },
    { value: 'possibleDuplicate', label: 'import.filterDuplicates' },
    { value: 'alreadyImported', label: 'import.filterImported' },
    { value: 'skipped', label: 'import.filterSkipped' },
  ];

  constructor() {
    effect(() => {
      if (this.facade.result()) this.imported.emit();
    });
  }

  ngOnInit(): void {
    void this.facade.loadCategories();
  }

  statusLabel(status: ImportRowStatus): TranslationKey {
    return STATUS_LABELS[status];
  }

  statusClass(status: ImportRowStatus): string {
    return STATUS_CLASSES[status];
  }

  filterCount(filter: ImportRowFilter): number {
    const preview = this.facade.preview();
    return preview ? rowsForFilter(preview, filter) : 0;
  }

  /** "Skipped" only appears once some row has been skipped. */
  isFilterVisible(filter: ImportRowFilter): boolean {
    return filter !== 'skipped' || this.filterCount(filter) > 0 || this.facade.filter() === filter;
  }

  rowKey(row: TransactionImportRow): string {
    return importRowKey(row);
  }

  /** Rows with errors, rows skipped automatically and rows already touched in the app can be corrected. */
  canCorrect(row: TransactionImportRow): boolean {
    return row.status === 'invalid' || row.isCorrected || !!row.skipReason;
  }

  /** Type chosen in the open correction form: the category only applies to expenses. */
  readonly editType = signal('');

  startEditing(row: TransactionImportRow): void {
    this.editType.set(row.type ?? '');
    this.facade.startEditing(row);
  }

  onEditTypeChanged(event: Event): void {
    this.editType.set((event.target as HTMLSelectElement).value);
  }

  onCorrectionSubmit(row: TransactionImportRow, event: Event): void {
    event.preventDefault();
    const form = event.target as HTMLFormElement;
    const field = (name: string) =>
      form.elements.namedItem(name) as HTMLInputElement | HTMLSelectElement | null;
    const type = field('type')?.value;
    const amount = (field('amount')?.value ?? '').trim();
    const parsedAmount = amount === '' ? null : Number(amount.replace(',', '.'));
    const isExpense = type === 'expense';
    void this.facade.correctRow(row, {
      type: type === 'expense' || type === 'income' ? type : null,
      date: field('date')?.value || null,
      description: field('description')?.value.trim() || null,
      amount: parsedAmount === null || Number.isNaN(parsedAmount) ? null : parsedAmount,
      category: isExpense ? field('category')?.value.trim() || null : null,
      isOneShot: isExpense && ((field('isOneShot') as HTMLInputElement | null)?.checked ?? false),
    });
  }

  onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0] ?? null;
    // Clear the input so that choosing the same (corrected) file again triggers a new preview.
    input.value = '';
    void this.facade.selectFile(file);
  }

  isSelectable(sheet: TransactionImportSheet): boolean {
    return sheet.status === 'included' || sheet.status === 'excluded';
  }

  onSheetToggled(name: string, event: Event): void {
    void this.facade.toggleSheet(name, (event.target as HTMLInputElement).checked);
  }

  /** Current drop-down value for an unmatched category. */
  mappingValue(category: UnmatchedCategory): string {
    const mapping = this.facade.categoryMappings()[category.name];
    if (mapping && 'categoryId' in mapping) return EXISTING_PREFIX + mapping.categoryId;
    if (mapping || this.customOpen().includes(category.name)) return CUSTOM_NAME;
    return SAME_NAME;
  }

  /** Name of the new category, shown in the input when renaming. */
  customNameValue(category: UnmatchedCategory): string {
    const mapping = this.facade.categoryMappings()[category.name];
    return mapping && 'newCategoryName' in mapping ? mapping.newCategoryName : category.name;
  }

  onMappingChanged(category: UnmatchedCategory, event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    this.setCustomOpen(category.name, value === CUSTOM_NAME);
    if (value === CUSTOM_NAME) return; // Wait for the name.
    void this.facade.mapCategories(
      [category.name],
      value.startsWith(EXISTING_PREFIX)
        ? { categoryId: value.slice(EXISTING_PREFIX.length) }
        : null,
    );
  }

  onCustomNameChanged(category: UnmatchedCategory, event: Event): void {
    const name = (event.target as HTMLInputElement).value.trim();
    if (!name) return;
    void this.facade.mapCategories([category.name], { newCategoryName: name });
  }

  useSuggestion(category: UnmatchedCategory): void {
    if (!category.suggestedCategoryId) return;
    this.setCustomOpen(category.name, false);
    void this.facade.mapCategories([category.name], { categoryId: category.suggestedCategoryId });
  }

  onCategoryChecked(name: string, event: Event): void {
    this.facade.toggleCategoryChecked(name, (event.target as HTMLInputElement).checked);
  }

  onAllCategoriesChecked(event: Event): void {
    this.facade.checkAllCategories((event.target as HTMLInputElement).checked);
  }

  onBulkTargetChanged(event: Event): void {
    this.bulkTarget.set((event.target as HTMLSelectElement).value);
  }

  onBulkNameChanged(event: Event): void {
    this.bulkName.set((event.target as HTMLInputElement).value);
  }

  canApplyBulk(): boolean {
    const target = this.bulkTarget();
    return (
      this.facade.checkedCategories().length > 0 &&
      !this.facade.isAnalyzing() &&
      (target === CUSTOM_NAME ? this.bulkName().trim().length > 0 : target.length > 0)
    );
  }

  applyBulk(): void {
    if (!this.canApplyBulk()) return;
    const target = this.bulkTarget();
    for (const name of this.facade.checkedCategories()) this.setCustomOpen(name, false);
    void this.facade.mapCheckedCategories(
      target === CUSTOM_NAME ? { newCategoryName: this.bulkName().trim() } : { categoryId: target },
    );
    this.bulkTarget.set('');
    this.bulkName.set('');
  }

  private setCustomOpen(name: string, open: boolean): void {
    const others = this.customOpen().filter((n) => n !== name);
    this.customOpen.set(open ? [...others, name] : others);
  }

  onIncludeDuplicatesChanged(event: Event): void {
    this.facade.setIncludePossibleDuplicates((event.target as HTMLInputElement).checked);
  }
}
