import { registerLocaleData } from '@angular/common';
import { LOCALE_ID, Provider, inject } from '@angular/core';
import { I18nService, Language, registerDictionary } from './i18n.service';

/**
 * Loads the texts and Angular locale data of a non-English language before the app starts,
 * so that the Italian dictionary is only downloaded by who uses it.
 */
export async function loadLanguage(language: Language): Promise<void> {
  if (language !== 'it') return;
  const [{ it }, locale] = await Promise.all([
    import('./translations/it'),
    import('@angular/common/locales/it'),
  ]);
  registerDictionary('it', it);
  registerLocaleData(locale.default);
}

/** Makes Angular's date/currency/number pipes follow the selected language. */
export function provideI18n(): Provider[] {
  return [{ provide: LOCALE_ID, useFactory: () => inject(I18nService).locale }];
}
