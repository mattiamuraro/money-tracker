import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { NotificationService } from '../services/notification.service';
import { TranslatePipe } from '../../i18n/translate.pipe';

@Component({
  selector: 'app-toast-host',
  standalone: true,
  imports: [TranslatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="toast-stack" aria-live="polite" aria-relevant="additions">
      @for (toast of notifications.notifications(); track toast.id) {
        <div
          class="toast"
          [class]="'toast toast-' + toast.type"
          [attr.role]="toast.type === 'error' ? 'alert' : 'status'"
          (mouseenter)="notifications.hold(toast.id)"
          (mouseleave)="notifications.release(toast.id)"
          (focusin)="notifications.hold(toast.id)"
          (focusout)="notifications.release(toast.id)"
        >
          <span class="toast-icon" aria-hidden="true">{{ icons[toast.type] }}</span>
          <p class="toast-message">{{ toast.message }}</p>
          @if (toast.action; as action) {
            <button class="toast-action" type="button" (click)="notifications.runAction(toast.id)">
              {{ action.label }}
            </button>
          }
          <button
            class="toast-close"
            type="button"
            [attr.aria-label]="'toast.dismiss' | t"
            (click)="notifications.dismiss(toast.id)"
          >
            ✕
          </button>
        </div>
      }
    </div>
  `,
})
export class ToastHostComponent {
  readonly notifications = inject(NotificationService);
  readonly icons: Record<string, string> = { success: '✓', error: '!', warning: '!', info: 'i' };
}
