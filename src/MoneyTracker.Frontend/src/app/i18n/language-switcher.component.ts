import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { I18nService, Language, SUPPORTED_LANGUAGES } from './i18n.service';
import { TranslatePipe } from './translate.pipe';

/** Compact EN/IT selector; changing language reloads the page. */
@Component({
  selector: 'app-language-switcher',
  standalone: true,
  imports: [TranslatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <select
      class="language-switcher"
      [value]="i18n.language()"
      (change)="change($event)"
      [attr.aria-label]="'nav.language' | t"
      [title]="'nav.language' | t"
    >
      @for (lang of languages; track lang.code) {
        <option [value]="lang.code" [selected]="lang.code === i18n.language()">
          {{ lang.code.toUpperCase() }}
        </option>
      }
    </select>
  `,
})
export class LanguageSwitcherComponent {
  protected readonly i18n = inject(I18nService);
  protected readonly languages = SUPPORTED_LANGUAGES;

  protected change(event: Event): void {
    this.i18n.setLanguage((event.target as HTMLSelectElement).value as Language);
  }
}
