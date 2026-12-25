import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideLucideIcons } from '@lucide/angular';
import { of, throwError } from 'rxjs';
import { provideSession } from '../../../testing/session';
import { ActivitiesApi, TasksApi } from '../../core/api/engagement.api';
import { LeadsApi } from '../../core/api/leads.api';
import { DirectoryService } from '../../core/services/directory.service';
import { ICONS } from '../../shared/ui/icons';
import { LeadDetail } from './lead-detail';

const lead = {
  id: '5',
  version: 1,
  firstName: 'Ada',
  lastName: 'Moreau',
  status: 'New',
  score: 20,
  source: 'Referral',
  createdAt: '2026-01-01',
};
const stale = () => throwError(() => new HttpErrorResponse({ status: 409, error: { code: 'stale', title: 'Someone else changed this.' } }));

describe('LeadDetail', () => {
  const api = { get: vi.fn(), changeStatus: vi.fn(), history: () => of([]) };

  async function qualify(current: object) {
    vi.clearAllMocks();
    api.get.mockReturnValueOnce(of(lead)).mockReturnValue(of(current));
    api.changeStatus.mockReturnValueOnce(stale()).mockReturnValue(of({ ...current, status: 'Qualified' }));
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideSession(['UpdateLead']),
        provideLucideIcons(...ICONS),
        { provide: LeadsApi, useValue: api },
        { provide: ActivitiesApi, useValue: { list: () => of({ items: [], page: 1, pageSize: 25, totalCount: 0 }) } },
        { provide: TasksApi, useValue: { list: () => of({ items: [], page: 1, pageSize: 25, totalCount: 0 }) } },
        { provide: DirectoryService, useValue: { members: () => of([]) } },
      ],
    });
    const fixture = TestBed.createComponent(LeadDetail);
    fixture.componentRef.setInput('id', '5');
    await fixture.whenStable();
    [...(fixture.nativeElement as HTMLElement).querySelectorAll('button')].find((b) => b.textContent!.trim() === 'Qualified')!.click();
    await fixture.whenStable();
  }

  it('repeats a status change when only something else about the lead changed', async () => {
    const assigned = { ...lead, version: 2, owner: { id: '1', name: 'Aiko' } };
    await qualify(assigned);
    expect(api.changeStatus).toHaveBeenLastCalledWith(assigned, 'Qualified');
  });

  it('leaves the status alone when somebody else changed it', async () => {
    await qualify({ ...lead, version: 2, status: 'Unqualified' });
    expect(api.changeStatus).toHaveBeenCalledOnce();
  });
});
