import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { provideLucideIcons } from '@lucide/angular';
import { Observable, of, throwError } from 'rxjs';
import { provideSession } from '../../../testing/session';
import { LeadsApi } from '../../core/api/leads.api';
import { DirectoryService } from '../../core/services/directory.service';
import { ICONS } from '../../shared/ui/icons';
import { LeadForm } from './lead-form';

describe('LeadForm', () => {
  const api = { create: vi.fn(), update: vi.fn(), get: vi.fn() };

  async function render(id?: string) {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideSession(['CreateLead', 'UpdateLead']),
        provideLucideIcons(...ICONS),
        { provide: LeadsApi, useValue: api },
        { provide: DirectoryService, useValue: { members: () => of([]) } },
      ],
    });
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(LeadForm);
    fixture.componentRef.setInput('id', id);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    const field = (label: string) =>
      [...element.querySelectorAll('mat-form-field')]
        .find((f) => f.querySelector('mat-label')?.textContent?.startsWith(label))!
        .querySelector('input')!;
    return {
      element,
      field,
      fill: (label: string, value: string) => {
        field(label).value = value;
        field(label).dispatchEvent(new Event('input'));
      },
      click: async (text: string) => {
        [...element.querySelectorAll('button')].find((b) => b.textContent!.includes(text))!.click();
        await fixture.whenStable();
      },
    };
  }

  beforeEach(() => vi.clearAllMocks());

  it('needs a name', async () => {
    const sent = vi.fn();
    api.create.mockReturnValue(new Observable(sent));
    const page = await render();
    await page.click('Create lead');
    expect(sent).not.toHaveBeenCalled();
    expect(page.element.querySelectorAll('mat-error')).toHaveLength(2);
  });

  it('warns about a duplicate and creates it when told to', async () => {
    const page = await render();
    page.fill('First name', 'Ada');
    page.fill('Last name', 'Moreau');
    const duplicate = {
      status: 409,
      error: { code: 'duplicate', details: [{ id: '9', name: 'Ada Moreau', email: null, phone: null, matchedOn: 'Name' }] },
    };
    api.create.mockReturnValueOnce(throwError(() => new HttpErrorResponse(duplicate)));
    await page.click('Create lead');
    expect(page.element.textContent).toContain('Ada Moreau');

    api.create.mockReturnValueOnce(of({ id: '10' }));
    await page.click('Save as a separate record');
    expect(api.create).toHaveBeenLastCalledWith(
      expect.objectContaining({ firstName: 'Ada', email: null, score: 50, allowDuplicate: true }),
    );
    expect(TestBed.inject(Router).navigate).toHaveBeenCalledWith(['/leads', '10']);
  });

  it('sends the version it was loaded with, so other changes are not overwritten', async () => {
    api.get.mockReturnValue(of({ id: '5', version: 77, firstName: 'Ada', lastName: 'Moreau', score: 20, source: 'Referral', email: null }));
    api.update.mockReturnValue(of({ id: '5' }));
    const page = await render('5');
    expect(page.field('First name').value).toBe('Ada');
    page.fill('Score', '35');
    await page.click('Save');
    expect(api.update).toHaveBeenCalledWith('5', expect.objectContaining({ version: 77, score: 35, source: 'Referral' }));
  });
});
