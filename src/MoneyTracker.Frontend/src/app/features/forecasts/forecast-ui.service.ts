import { Injectable, inject, signal } from '@angular/core';
import {
  NotificationAction,
  NotificationService,
} from '../../shared/services/notification.service';

/**
 * Forecast feature UI state: saving flags plus the last outcome message,
 * which is also surfaced to the user as a toast.
 */
@Injectable({ providedIn: 'root' })
export class ForecastUIService {
  private readonly notifications = inject(NotificationService);

  readonly isSavingIncome = signal(false);
  readonly isSavingExpense = signal(false);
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

  setSavingIncome(saving: boolean): void {
    this.isSavingIncome.set(saving);
  }

  setSavingExpense(saving: boolean): void {
    this.isSavingExpense.set(saving);
  }
}
