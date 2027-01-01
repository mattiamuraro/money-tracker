export type ImportRowStatus =
  'valid' | 'invalid' | 'alreadyImported' | 'possibleDuplicate' | 'skipped';

export interface TransactionImportRow {
  sheet: string;
  rowNumber: number;
  type: 'expense' | 'income' | null;
  date: string | null;
  description: string | null;
  amount: number | null;
  /** Category the row will be stored under, after any mapping. */
  category: string | null;
  /** Category written in the file, when a mapping replaced it. */
  sourceCategory: string | null;
  isNewCategory: boolean;
  isOneShot: boolean;
  /** The values come from a correction made in the app. */
  isCorrected: boolean;
  /** Why a skipped row was left out automatically (no description or no amount); null when skipped by the user. */
  skipReason: string | null;
  status: ImportRowStatus;
  errors: string[];
}

export interface TransactionImportPreview {
  fileErrors: string[];
  rows: TransactionImportRow[];
  newCategories: string[];
  /** Expense categories of the file without an exact match among the existing ones. */
  unmatchedCategories: UnmatchedCategory[];
  /** Every non-empty sheet of the workbook, also when `fileErrors` is set. */
  sheets: TransactionImportSheet[];
  totalRows: number;
  validCount: number;
  invalidCount: number;
  alreadyImportedCount: number;
  possibleDuplicateCount: number;
  /** Rows left out, by the user or automatically (no description or no amount). */
  skippedCount: number;
  expenseCount: number;
  incomeCount: number;
  expenseTotal: number;
  incomeTotal: number;
  fromDate: string | null;
  toDate: string | null;
}

export type ImportSheetStatus = 'included' | 'excluded' | 'noTransactions' | 'unreadable';

export interface TransactionImportSheet {
  name: string;
  status: ImportSheetStatus;
  /** Transaction rows found, also for excluded sheets. */
  rowCount: number;
  /** Why an unreadable sheet cannot be imported. */
  problem: string | null;
}

export interface UnmatchedCategory {
  /** Category name as written in the file. */
  name: string;
  rowCount: number;
  /** Closest existing category, if any looks similar. */
  suggestedCategoryId: string | null;
  suggestedCategoryName: string | null;
  /** Current mapping: an existing category… */
  mappedCategoryId: string | null;
  /** …or the name of the category to create (defaults to `name`). */
  newCategoryName: string | null;
}

/** How a file category is resolved. Without a mapping a category with the same name is created. */
export interface CategoryMapping {
  source: string;
  categoryId?: string | null;
  newCategoryName?: string | null;
}

/** Values typed in the app for a row of the file, or `skip` to leave it out. */
export interface RowCorrection {
  sheet: string;
  rowNumber: number;
  skip?: boolean;
  type?: 'expense' | 'income' | null;
  /** ISO date (yyyy-MM-dd). */
  date?: string | null;
  description?: string | null;
  amount?: number | null;
  category?: string | null;
  isOneShot?: boolean;
}

export type RowCorrectionValues = Omit<RowCorrection, 'sheet' | 'rowNumber' | 'skip'>;

/** Sent with the file to the preview and import endpoints. */
export interface ImportOptions {
  sheets?: string[] | null;
  categoryMappings?: CategoryMapping[] | null;
  rowCorrections?: RowCorrection[] | null;
  includePossibleDuplicates?: boolean;
}

export type CategoryMappingTarget = { categoryId: string } | { newCategoryName: string };

export interface TransactionImportResult {
  importedExpenses: number;
  importedIncomes: number;
  skippedAlreadyImported: number;
  skippedPossibleDuplicates: number;
  skippedByUser: number;
  createdCategories: string[];
}

export type ImportRowFilter =
  'all' | 'invalid' | 'possibleDuplicate' | 'alreadyImported' | 'skipped';

/** Matches the server limit (TransactionImportFormat.MaxFileSizeBytes). */
export const MAX_IMPORT_FILE_BYTES = 5 * 1024 * 1024;

export const XLSX_CONTENT_TYPE =
  'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet';
