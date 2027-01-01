import { Injectable, signal } from '@angular/core';
import { en, TranslationKey } from './translations/en';
import { setUnreachableServerMessage } from '../shared/utils/api-error';

export type Language = 'en' | 'it';
export type TranslationParams = Record<string, string | number | null | undefined>;

export const SUPPORTED_LANGUAGES: { code: Language; label: string; locale: string }[] = [
  { code: 'en', label: 'English', locale: 'en-US' },
  { code: 'it', label: 'Italiano', locale: 'it-IT' },
];

/** English is bundled; other languages are loaded on demand at startup (see `loadLanguage`). */
const dictionaries: Partial<Record<Language, Record<TranslationKey, string>>> = { en };

export function registerDictionary(
  language: Language,
  dictionary: Record<TranslationKey, string>,
): void {
  dictionaries[language] = dictionary;
}
export const LANGUAGE_STORAGE_KEY = 'money-tracker.lang';

/**
 * Minimal runtime translation service.
 * The language is chosen once at startup (stored preference, else browser language) and
 * also drives Angular's LOCALE_ID, so dates and amounts follow it. Changing language reloads
 * the page so that every pipe and formatter picks up the new locale consistently.
 */
@Injectable({ providedIn: 'root' })
export class I18nService {
  readonly language = signal<Language>(detectLanguage());

  constructor() {
    if (typeof document !== 'undefined') {
      document.documentElement.lang = this.language();
    }
    setUnreachableServerMessage(this.t('errors.unreachable'));
  }

  get locale(): string {
    return SUPPORTED_LANGUAGES.find((l) => l.code === this.language())!.locale;
  }

  t(key: TranslationKey, params?: TranslationParams): string {
    const template = dictionaries[this.language()]?.[key] ?? en[key] ?? key;
    return params ? interpolate(template, params) : template;
  }

  /** Picks `<key>.one` or `<key>.other` according to `count` (also available as `{count}`). */
  plural(key: string, count: number, params?: TranslationParams): string {
    const suffix = new Intl.PluralRules(this.locale).select(count) === 'one' ? 'one' : 'other';
    return this.t(`${key}.${suffix}` as TranslationKey, { count, ...params });
  }

  setLanguage(language: Language, reload = true): void {
    if (language === this.language()) return;
    try {
      localStorage.setItem(LANGUAGE_STORAGE_KEY, language);
    } catch {
      // storage unavailable: the choice only lasts for this page
    }
    this.language.set(language);
    if (reload) window.location.reload();
  }
}

export function detectLanguage(): Language {
  try {
    const stored = localStorage.getItem(LANGUAGE_STORAGE_KEY);
    if (stored === 'en' || stored === 'it') return stored;
  } catch {
    // ignore
  }
  const browser = (typeof navigator !== 'undefined' && navigator.language) || 'en';
  return browser.toLowerCase().startsWith('it') ? 'it' : 'en';
}

function interpolate(template: string, params: TranslationParams): string {
  return template.replace(/\{(\w+)\}/g, (match, name: string) =>
    name in params ? String(params[name] ?? '') : match,
  );
}
