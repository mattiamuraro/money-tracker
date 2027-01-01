import { Injectable, signal } from '@angular/core';

/** Optional button shown in the toast, e.g. "Undo". Clicking it dismisses the toast. */
export interface NotificationAction {
  label: string;
  run: () => void | Promise<void>;
}

export interface Notification {
  id: string;
  type: 'success' | 'error' | 'warning' | 'info';
  message: string;
  duration: number;
  action?: NotificationAction;
}

/** Toasts with an action stay longer, so there is time to react. */
export const ACTION_TOAST_DURATION = 8000;

/**
 * Centralized toast notifications. Rendered by `ToastHostComponent`.
 * Errors stay longer on screen than confirmations; identical messages are not stacked.
 */
@Injectable({ providedIn: 'root' })
export class NotificationService {
  private readonly items = signal<Notification[]>([]);
  private readonly timers = new Map<string, ReturnType<typeof setTimeout>>();
  private sequence = 0;

  readonly notifications = this.items.asReadonly();

  success(message: string, duration?: number, action?: NotificationAction): void {
    this.add('success', message, duration ?? (action ? ACTION_TOAST_DURATION : 3500), action);
  }

  error(message: string, duration = 7000): void {
    this.add('error', message, duration);
  }

  warning(message: string, duration = 5000): void {
    this.add('warning', message, duration);
  }

  info(message: string, duration = 3500): void {
    this.add('info', message, duration);
  }

  /** Runs the toast's action (once) and closes it. */
  runAction(notificationId: string): void {
    const action = this.items().find((n) => n.id === notificationId)?.action;
    this.dismiss(notificationId);
    if (action) void action.run();
  }

  dismiss(notificationId: string): void {
    const timer = this.timers.get(notificationId);
    if (timer) clearTimeout(timer);
    this.timers.delete(notificationId);
    this.items.update((current) => current.filter((n) => n.id !== notificationId));
  }

  /** Pauses auto-dismiss (e.g. while hovered) so the message can be read. */
  hold(notificationId: string): void {
    const timer = this.timers.get(notificationId);
    if (timer) clearTimeout(timer);
    this.timers.delete(notificationId);
  }

  release(notificationId: string): void {
    const notification = this.items().find((n) => n.id === notificationId);
    if (notification && notification.duration > 0) this.schedule(notification.id, 2000);
  }

  private add(
    type: Notification['type'],
    message: string,
    duration: number,
    action?: NotificationAction,
  ): void {
    if (!message) return;

    const duplicate = this.items().find((n) => n.type === type && n.message === message);
    if (duplicate) this.dismiss(duplicate.id);

    const id = `notification-${++this.sequence}`;
    // Keep the stack short: drop the oldest when more than four are visible.
    this.items.update((current) => [...current.slice(-3), { id, type, message, duration, action }]);
    for (const stale of this.timers.keys()) {
      if (!this.items().some((n) => n.id === stale)) this.dismiss(stale);
    }

    if (duration > 0) this.schedule(id, duration);
  }

  private schedule(id: string, duration: number): void {
    this.timers.set(
      id,
      setTimeout(() => this.dismiss(id), duration),
    );
  }
}
