import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';
import { MonthNavigatorComponent, toMonthValue } from './month-navigator.component';

describe('MonthNavigatorComponent', () => {
  function create(month: string) {
    const fixture = TestBed.createComponent(MonthNavigatorComponent);
    fixture.componentRef.setInput('month', month);
    const emitted: string[] = [];
    fixture.componentInstance.monthChange.subscribe((value) => emitted.push(value));
    fixture.detectChanges();
    return { fixture, emitted };
  }

  it('steps across year boundaries', () => {
    const { fixture, emitted } = create('2026-01');
    fixture.componentInstance.shift(-1);
    fixture.componentInstance.shift(1);
    expect(emitted).toEqual(['2025-12', '2026-02']);

    const december = create('2026-12');
    december.fixture.componentInstance.shift(1);
    expect(december.emitted).toEqual(['2027-01']);
  });

  it('offers a shortcut back to the current month only when elsewhere', () => {
    const current = create(toMonthValue(new Date()));
    expect(current.fixture.nativeElement.querySelector('.month-nav-today')).toBeNull();

    const past = create('2020-05');
    const button = past.fixture.nativeElement.querySelector(
      '.month-nav-today',
    ) as HTMLButtonElement;
    button.click();
    expect(past.emitted).toEqual([toMonthValue(new Date())]);
  });
});
