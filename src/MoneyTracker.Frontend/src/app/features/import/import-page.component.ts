import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { TranslatePipe, TranslatePluralPipe } from '../../i18n/translate.pipe';
import { TranslationKey } from '../../i18n/translations/en';
import { ImportFacadeService, MAX_VISIBLE_IMPORT_ROWS } from './import-facade.service';
import { ImportRowFilter, ImportRowStatus, XLSX_CONTENT_TYPE } from './import.models';

const STATUS_LABELS: Record<ImportRowStatus, TranslationKey> = {
  valid: 'import.statusValid',
  invalid: 'import.statusInvalid',
  possibleDuplicate: 'import.statusPossibleDuplicate',
  alreadyImported: 'import.statusAlreadyImported',
};

const STATUS_CLASSES: Record<ImportRowStatus, string> = {
  valid: 'status-linked',
  invalid: 'status-error',
  possibleDuplicate: 'status-overdue',
  alreadyImported: '',
};

@Component({
  selector: 'app-import-page',
  templateUrl: './import-page.component.html',
  styleUrl: './import-page.component.css',
  standalone: true,
  imports: [CurrencyPipe, DatePipe, RouterLink, TranslatePipe, TranslatePluralPipe],
  providers: [ImportFacadeService],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ImportPageComponent {
  readonly facade = inject(ImportFacadeService);
  readonly acceptedTypes = `.xlsx,${XLSX_CONTENT_TYPE}`;
  readonly maxVisibleRows = MAX_VISIBLE_IMPORT_ROWS;

  readonly filters: { value: ImportRowFilter; label: TranslationKey }[] = [
    { value: 'all', label: 'import.filterAll' },
    { value: 'invalid', label: 'import.filterErrors' },
    { value: 'possibleDuplicate', label: 'import.filterDuplicates' },
    { value: 'alreadyImported', label: 'import.filterImported' },
  ];

  statusLabel(status: ImportRowStatus): TranslationKey {
    return STATUS_LABELS[status];
  }

  statusClass(status: ImportRowStatus): string {
    return STATUS_CLASSES[status];
  }

  filterCount(filter: ImportRowFilter): number {
    const preview = this.facade.preview();
    if (!preview) return 0;
    switch (filter) {
      case 'invalid':
        return preview.invalidCount;
      case 'possibleDuplicate':
        return preview.possibleDuplicateCount;
      case 'alreadyImported':
        return preview.alreadyImportedCount;
      default:
        return preview.totalRows;
    }
  }

  onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0] ?? null;
    // Clear the input so that choosing the same (corrected) file again triggers a new preview.
    input.value = '';
    void this.facade.selectFile(file);
  }

  onIncludeDuplicatesChanged(event: Event): void {
    this.facade.setIncludePossibleDuplicates((event.target as HTMLInputElement).checked);
  }
}
