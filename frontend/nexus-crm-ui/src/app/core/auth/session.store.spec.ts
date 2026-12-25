import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { AuthApi } from '../api/auth.api';
import { SessionStore } from './session.store';

describe('SessionStore', () => {
  const api = {
    session: vi.fn(() =>
      of({ user: { firstName: 'Maya', lastName: 'Okafor', currency: 'EUR', permissions: ['CreateLead'], organization: { id: '1' } } }),
    ),
    logout: vi.fn(() => of(undefined)),
    switchOrganization: vi.fn(() => of(undefined)),
  };
  let store: SessionStore;

  beforeEach(() => {
    vi.clearAllMocks();
    TestBed.configureTestingModule({ providers: [{ provide: AuthApi, useValue: api }] });
    store = TestBed.inject(SessionStore);
    vi.spyOn(store, 'startOver').mockImplementation(() => undefined);
  });

  it('allows nothing before anybody signed in', () => {
    expect(store.can('CreateLead')).toBe(false);
    expect(store.name()).toBe('');
  });

  it('takes name, currency and permissions from the server', async () => {
    await store.refresh();
    expect(store.name()).toBe('Maya Okafor');
    expect(store.currency()).toBe('EUR');
    expect(store.can('DeleteLead', 'CreateLead')).toBe(true);
    expect(store.can('DeleteLead')).toBe(false);
  });

  it('reloads the page after switching, so nothing of the other organization stays in memory', async () => {
    await store.switchOrganization('2');
    expect(api.switchOrganization).toHaveBeenCalledWith('2');
    expect(store.startOver).toHaveBeenCalledWith('/');
  });

  it('stays signed in when signing out fails', async () => {
    api.logout.mockReturnValueOnce(throwError(() => new Error('offline')));
    await expect(store.logout()).rejects.toThrow('offline');
    expect(store.startOver).not.toHaveBeenCalled();
  });
});
