import { Pipe, PipeTransform, inject } from '@angular/core';
import { I18nService, TranslationParams } from './i18n.service';
import { TranslationKey } from './translations/en';

/** `{{ 'nav.overview' | t }}` or `{{ 'list.rows' | t: { count: 3 } }}` */
@Pipe({ name: 't', standalone: true })
export class TranslatePipe implements PipeTransform {
  private readonly i18n = inject(I18nService);

  transform(key: TranslationKey, params?: TranslationParams): string {
    return this.i18n.t(key, params);
  }
}

/** `{{ 'payments.recorded' | tp: count }}` – plural form chosen from `count`. */
@Pipe({ name: 'tp', standalone: true })
export class TranslatePluralPipe implements PipeTransform {
  private readonly i18n = inject(I18nService);

  transform(key: string, count: number, params?: TranslationParams): string {
    return this.i18n.plural(key, count, params);
  }
}
