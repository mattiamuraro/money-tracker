import { Injectable, inject, signal } from '@angular/core';
import { I18nService } from '../../i18n/i18n.service';

export interface ConfirmationDialogOptions {
  title?: string;
  message: string;
  /** Optional secondary line, rendered below the message in a muted style. */
  details?: string;
  confirmButtonText?: string;
  cancelButtonText?: string;
  isDangerous?: boolean;
}

export interface DialogChoice<T extends string> {
  value: T;
  label: string;
  variant?: 'primary' | 'secondary' | 'danger';
}

export interface DialogChoiceOptions<T extends string> {
  title: string;
  message: string;
  details?: string;
  choices: DialogChoice<T>[];
  cancelButtonText?: string;
}

export interface DialogAction {
  value: string;
  label: string;
  variant: 'primary' | 'secondary' | 'danger';
}

export interface DialogState {
  isVisible: boolean;
  title: string;
  message: string;
  details?: string;
  cancelButtonText: string;
  actions: DialogAction[];
}

const hiddenState: DialogState = {
  isVisible: false,
  title: '',
  message: '',
  cancelButtonText: 'Cancel',
  actions: [],
};

/**
 * Promise based modal dialog. `show` asks a yes/no question, `choose` offers several
 * actions; dismissing (Cancel, Escape, click outside) always resolves to "no action".
 */
@Injectable({ providedIn: 'root' })
export class ConfirmationDialogService {
  private readonly i18n = inject(I18nService);
  private readonly current = signal<DialogState>(hiddenState);
  private resolveCallback?: (value: string | null) => void;

  readonly state = this.current.asReadonly();

  public getCurrentState(): DialogState {
    return this.current();
  }

  public async show(options: ConfirmationDialogOptions): Promise<boolean> {
    const result = await this.open({
      isVisible: true,
      title: options.title ?? this.i18n.t('dialog.confirmTitle'),
      message: options.message,
      details: options.details,
      cancelButtonText: options.cancelButtonText ?? this.i18n.t('common.cancel'),
      actions: [
        {
          value: 'confirm',
          label: options.confirmButtonText ?? this.i18n.t('dialog.confirm'),
          variant: options.isDangerous ? 'danger' : 'primary',
        },
      ],
    });
    return result === 'confirm';
  }

  public choose<T extends string>(options: DialogChoiceOptions<T>): Promise<T | null> {
    return this.open({
      isVisible: true,
      title: options.title,
      message: options.message,
      details: options.details,
      cancelButtonText: options.cancelButtonText ?? this.i18n.t('common.cancel'),
      actions: options.choices.map((choice) => ({
        value: choice.value,
        label: choice.label,
        variant: choice.variant ?? 'secondary',
      })),
    }) as Promise<T | null>;
  }

  public select(value: string): void {
    this.close(value);
  }

  public confirm(): void {
    this.close(this.current().actions[0]?.value ?? null);
  }

  public cancel(): void {
    this.close(null);
  }

  private open(state: DialogState): Promise<string | null> {
    // A new dialog supersedes a pending one; the old question resolves as cancelled.
    this.resolveCallback?.(null);
    return new Promise((resolve) => {
      this.resolveCallback = resolve;
      this.current.set(state);
    });
  }

  private close(value: string | null): void {
    const resolve = this.resolveCallback;
    this.resolveCallback = undefined;
    this.current.set(hiddenState);
    resolve?.(value);
  }
}
