import { TestBed } from '@angular/core/testing';
import { provideLucideIcons } from '@lucide/angular';
import { provideSession } from '../../../testing/session';
import { ICONS } from '../ui/icons';
import { niceMax } from './column-chart';
import { Ribbon, stageTone } from './ribbon';
import { StagePath } from './stage-path';

describe('charts', () => {
  it.each([
    [0, 1],
    [7, 10],
    [180, 200],
    [210, 250],
    [1000, 1000],
  ])('ends an axis for %i at %i', (value, max) => expect(niceMax(value)).toBe(max));

  it('spreads the colour ramp from the first to the last stage', () => {
    expect([0, 1, 2].map((i) => stageTone(i, 3))).toEqual(['s1', 's3', 's5']);
    expect(stageTone(0, 1)).toBe('s3');
  });

  it('lists empty stages in the ribbon legend but gives them no band', async () => {
    TestBed.configureTestingModule({ providers: [provideSession()] });
    const fixture = TestBed.createComponent(Ribbon);
    fixture.componentRef.setInput('parts', [
      { label: 'Discovery', value: 500, count: 1 },
      { label: 'Proposal', value: 0, count: 0 },
    ]);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    expect(element.querySelectorAll('.band span')).toHaveLength(1);
    expect(element.querySelectorAll('dt')).toHaveLength(2);
    expect(element.textContent).toContain('1 dealProposal');
  });

  it('marks the current stage and offers the others', async () => {
    TestBed.configureTestingModule({ providers: [provideLucideIcons(...ICONS)] });
    const fixture = TestBed.createComponent(StagePath);
    fixture.componentRef.setInput(
      'steps',
      ['A', 'B', 'C'].map((id) => ({ id, label: id })),
    );
    fixture.componentRef.setInput('current', 'B');
    const picked = vi.fn();
    fixture.componentInstance.picked.subscribe(picked);
    await fixture.whenStable();
    const buttons = [...(fixture.nativeElement as HTMLElement).querySelectorAll('button')];
    expect(buttons.map((b) => b.getAttribute('aria-current'))).toEqual([null, 'step', null]);
    buttons[1].click();
    buttons[2].click();
    expect(picked.mock.calls).toEqual([['C']]);
  });
});
