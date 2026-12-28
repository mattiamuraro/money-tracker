export type ImportRowStatus = 'valid' | 'invalid' | 'alreadyImported' | 'possibleDuplicate';

export interface TransactionImportRow {
  sheet: string;
  rowNumber: number;
  type: 'expense' | 'income' | null;
  date: string | null;
  description: string | null;
  amount: number | null;
  category: string | null;
  isNewCategory: boolean;
  isOneShot: boolean;
  status: ImportRowStatus;
  errors: string[];
}

export interface TransactionImportPreview {
  fileErrors: string[];
  rows: TransactionImportRow[];
  newCategories: string[];
  sheets: TransactionImportSheet[];
  skippedSheets: string[];
  totalRows: number;
  validCount: number;
  invalidCount: number;
  alreadyImportedCount: number;
  possibleDuplicateCount: number;
  expenseCount: number;
  incomeCount: number;
  expenseTotal: number;
  incomeTotal: number;
  fromDate: string | null;
  toDate: string | null;
}

export interface TransactionImportSheet {
  name: string;
  rowCount: number;
}

export interface TransactionImportResult {
  importedExpenses: number;
  importedIncomes: number;
  skippedAlreadyImported: number;
  skippedPossibleDuplicates: number;
  createdCategories: string[];
}

export type ImportRowFilter = 'all' | 'invalid' | 'possibleDuplicate' | 'alreadyImported';

/** Matches the server limit (TransactionImportFormat.MaxFileSizeBytes). */
export const MAX_IMPORT_FILE_BYTES = 5 * 1024 * 1024;

export const XLSX_CONTENT_TYPE =
  'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet';
