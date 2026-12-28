import { TestBed } from '@angular/core/testing';
import { afterEach, describe, expect, it } from 'vitest';
import { I18nService, LANGUAGE_STORAGE_KEY, registerDictionary } from './i18n.service';
import { en } from './translations/en';
import { it as italian } from './translations/it';

describe('I18nService', () => {
  registerDictionary('it', italian);
  afterEach(() => localStorage.clear());

  const create = (language?: 'en' | 'it') => {
    if (language) localStorage.setItem(LANGUAGE_STORAGE_KEY, language);
    TestBed.resetTestingModule();
    return TestBed.inject(I18nService);
  };

  it('uses the stored language and interpolates parameters', () => {
    const i18n = create('it');
    expect(i18n.locale).toBe('it-IT');
    expect(i18n.t('payments.listTitle', { month: 'gennaio 2027' })).toBe('Spese di gennaio 2027');
    expect(document.documentElement.lang).toBe('it');
  });

  it('picks the plural form from the count', () => {
    const i18n = create('en');
    expect(i18n.plural('unit.M', 1)).toBe('month');
    expect(i18n.plural('unit.M', 3)).toBe('months');
    expect(i18n.plural('overview.overdue', 2)).toBe('2 forecasts are overdue');
  });

  it('stores the chosen language without reloading when asked', () => {
    const i18n = create('en');
    i18n.setLanguage('it', false);
    expect(localStorage.getItem(LANGUAGE_STORAGE_KEY)).toBe('it');
    expect(i18n.t('nav.transactions')).toBe('Movimenti');
  });

  it('has a non-empty Italian text for every key with the same placeholders', () => {
    const placeholders = (text: string) => (text.match(/\{\w+\}/g) ?? []).sort().join(',');
    for (const key of Object.keys(en) as (keyof typeof en)[]) {
      expect(italian[key], key).toBeTruthy();
      expect(placeholders(italian[key]), key).toBe(placeholders(en[key]));
    }
  });
});
