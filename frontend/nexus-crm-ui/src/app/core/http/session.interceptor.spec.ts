import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { SessionStore } from '../auth/session.store';
import { sessionInterceptor } from './session.interceptor';

const user = { firstName: 'Maya', lastName: 'Okafor', permissions: ['ViewReports'] };

describe('sessionInterceptor', () => {
  let http: HttpClient;
  let server: HttpTestingController;
  let session: SessionStore;
  let navigate: ReturnType<typeof vi.spyOn>;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(withInterceptors([sessionInterceptor])), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpClient);
    server = TestBed.inject(HttpTestingController);
    session = TestBed.inject(SessionStore);
    navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const refreshed = session.refresh();
    server.expectOne('/api/v1/auth/session').flush({ user });
    await refreshed;
  });

  it('goes to sign in when the session ended', async () => {
    const answer = firstValueFrom(http.get('/api/v1/leads'));
    server.expectOne('/api/v1/leads').flush(null, { status: 401, statusText: 'Unauthorized' });
    await expect(answer).rejects.toMatchObject({ status: 401 });
    expect(session.user()).toBeNull();
    expect(navigate).toHaveBeenCalledWith(['/login'], { queryParams: { returnUrl: '/', expired: true } });
  });

  it('asks for the current permissions after a refusal, and still reports it', async () => {
    const answer = firstValueFrom(http.get('/api/v1/reports/leads'));
    server.expectOne('/api/v1/reports/leads').flush(null, { status: 403, statusText: 'Forbidden' });
    server.expectOne('/api/v1/auth/session').flush({ user: { ...user, permissions: [] } });
    await expect(answer).rejects.toMatchObject({ status: 403 });
    expect(session.can('ViewReports')).toBe(false);
  });
});
