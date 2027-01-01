import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  HostListener,
  effect,
  inject,
  viewChild,
} from '@angular/core';
import { ConfirmationDialogService } from '../services/confirmation-dialog.service';

@Component({
  selector: 'app-confirmation-dialog',
  templateUrl: './confirmation-dialog.component.html',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ConfirmationDialogComponent {
  readonly dialog = inject(ConfirmationDialogService);
  private readonly container = viewChild<ElementRef<HTMLElement>>('container');
  private previouslyFocused: HTMLElement | null = null;

  constructor() {
    effect(() => {
      const visible = this.dialog.state().isVisible;
      if (visible) {
        this.previouslyFocused = document.activeElement as HTMLElement | null;
        // Wait for the dialog to render, then focus the safest action (Cancel).
        queueMicrotask(() => setTimeout(() => this.focusInitial()));
      } else if (this.previouslyFocused) {
        const target = this.previouslyFocused;
        this.previouslyFocused = null;
        setTimeout(() => target.isConnected && target.focus({ preventScroll: true }));
      }
    });
  }

  @HostListener('document:keydown', ['$event'])
  onKeydown(event: KeyboardEvent): void {
    if (!this.dialog.state().isVisible) return;

    if (event.key === 'Escape') {
      event.preventDefault();
      this.dialog.cancel();
      return;
    }

    if (event.key === 'Tab') {
      this.trapFocus(event);
    }
  }

  private focusInitial(): void {
    const root = this.container()?.nativeElement;
    root?.querySelector<HTMLElement>('[data-autofocus]')?.focus();
  }

  private trapFocus(event: KeyboardEvent): void {
    const root = this.container()?.nativeElement;
    if (!root) return;

    const focusable = Array.from(root.querySelectorAll<HTMLElement>('button:not([disabled])'));
    if (!focusable.length) return;

    const first = focusable[0];
    const last = focusable[focusable.length - 1];
    const active = document.activeElement;

    if (event.shiftKey && (active === first || !root.contains(active))) {
      event.preventDefault();
      last.focus();
    } else if (!event.shiftKey && (active === last || !root.contains(active))) {
      event.preventDefault();
      first.focus();
    }
  }
}
