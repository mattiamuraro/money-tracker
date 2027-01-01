import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { NotificationService } from './notification.service';

describe('NotificationService', () => {
  let service: NotificationService;

  beforeEach(() => {
    vi.useFakeTimers();
    service = new NotificationService();
  });

  afterEach(() => vi.useRealTimers());

  it('auto-dismisses after the duration', () => {
    service.success('Saved', 1000);
    expect(service.notifications()).toHaveLength(1);
    vi.advanceTimersByTime(1000);
    expect(service.notifications()).toHaveLength(0);
  });

  it('does not stack identical messages', () => {
    service.error('Failed');
    service.error('Failed');
    expect(service.notifications()).toHaveLength(1);
  });

  it('keeps at most four notifications', () => {
    for (let i = 0; i < 6; i++) service.info(`Message ${i}`);
    expect(service.notifications().map((n) => n.message)).toEqual([
      'Message 2',
      'Message 3',
      'Message 4',
      'Message 5',
    ]);
  });

  it('ignores empty messages and pauses while held', () => {
    service.success('');
    expect(service.notifications()).toHaveLength(0);

    service.success('Hold me', 1000);
    const id = service.notifications()[0].id;
    service.hold(id);
    vi.advanceTimersByTime(5000);
    expect(service.notifications()).toHaveLength(1);

    service.release(id);
    vi.advanceTimersByTime(2000);
    expect(service.notifications()).toHaveLength(0);
  });

  it('runs the action once, closes the toast and keeps action toasts longer', () => {
    const run = vi.fn();
    service.success('Deleted', undefined, { label: 'Undo', run });
    const [toast] = service.notifications();
    expect(toast.action?.label).toBe('Undo');

    vi.advanceTimersByTime(4000);
    expect(service.notifications()).toHaveLength(1);

    service.runAction(toast.id);
    service.runAction(toast.id);
    expect(run).toHaveBeenCalledTimes(1);
    expect(service.notifications()).toHaveLength(0);
  });
});
