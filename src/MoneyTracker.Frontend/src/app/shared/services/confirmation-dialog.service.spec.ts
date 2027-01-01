import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';
import { ConfirmationDialogService } from './confirmation-dialog.service';

describe('ConfirmationDialogService', () => {
  it('resolves show() to true on confirm and false on cancel', async () => {
    const service = TestBed.inject(ConfirmationDialogService);

    const confirmed = service.show({ message: 'Delete?', isDangerous: true });
    expect(service.state().isVisible).toBe(true);
    expect(service.state().actions[0].variant).toBe('danger');
    service.confirm();
    await expect(confirmed).resolves.toBe(true);
    expect(service.state().isVisible).toBe(false);

    const cancelled = service.show({ message: 'Delete?' });
    service.cancel();
    await expect(cancelled).resolves.toBe(false);
  });

  it('resolves choose() to the selected value, or null when dismissed', async () => {
    const service = TestBed.inject(ConfirmationDialogService);
    const choices = [
      { value: 'Skip' as const, label: 'Skip' },
      { value: 'Reopen' as const, label: 'Reopen' },
    ];

    const picked = service.choose({ title: 't', message: 'm', choices });
    service.select('Reopen');
    await expect(picked).resolves.toBe('Reopen');

    const dismissed = service.choose({ title: 't', message: 'm', choices });
    service.cancel();
    await expect(dismissed).resolves.toBeNull();
  });

  it('cancels a pending question when a new dialog opens', async () => {
    const service = TestBed.inject(ConfirmationDialogService);
    const first = service.show({ message: 'First' });
    const second = service.show({ message: 'Second' });

    await expect(first).resolves.toBe(false);
    expect(service.state().message).toBe('Second');
    service.confirm();
    await expect(second).resolves.toBe(true);
  });
});
