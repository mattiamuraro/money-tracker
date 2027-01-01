import { Injectable, inject, signal } from '@angular/core';
import {
  NotificationAction,
  NotificationService,
} from '../../shared/services/notification.service';

/**
 * Payment feature UI state: saving flags plus the last outcome message,
 * which is also surfaced to the user as a toast.
 */
@Injectable({ providedIn: 'root' })
export class PaymentUIService {
  private readonly notifications = inject(NotificationService);

  readonly isSavingPayment = signal(false);
  readonly isSavingCategory = signal(false);
  readonly successMessage = signal('');
  readonly errorMessage = signal('');

  setSuccessMessage(message: string, action?: NotificationAction): void {
    this.successMessage.set(message);
    this.notifications.success(message, undefined, action);
  }

  setErrorMessage(message: string): void {
    this.errorMessage.set(message);
    this.notifications.error(message);
  }

  clearMessages(): void {
    this.successMessage.set('');
    this.errorMessage.set('');
  }

  setSavingPayment(saving: boolean): void {
    this.isSavingPayment.set(saving);
  }

  setSavingCategory(saving: boolean): void {
    this.isSavingCategory.set(saving);
  }
}
