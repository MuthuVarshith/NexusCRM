import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { HttpErrorResponse } from '@angular/common/http';
import { provideLucideIcons } from '@lucide/angular';
import { Observable, of, throwError } from 'rxjs';
import { AuthApi } from '../../core/api/auth.api';
import { ICONS } from '../../shared/ui/icons';
import { localPath, Login } from './login';

describe('localPath', () => {
  it.each([
    ['/leads?page=2', '/leads?page=2'],
    ['https://evil.example', '/'],
    ['//evil.example', '/'],
    ['/\\evil.example', '/'],
    [undefined, '/'],
  ])('turns %s into %s', (from, to) => expect(localPath(from)).toBe(to));
});

describe('Login', () => {
  const api = { login: vi.fn(), session: vi.fn(() => of({ user: null })) };

  async function render() {
    vi.clearAllMocks();
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideLucideIcons(...ICONS), { provide: AuthApi, useValue: api }] });
    const fixture = TestBed.createComponent(Login);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    return {
      fixture,
      element,
      fill: (type: string, value: string) => {
        const input = element.querySelector<HTMLInputElement>(`input[type=${type}]`)!;
        input.value = value;
        input.dispatchEvent(new Event('input'));
      },
      submit: async () => {
        element.querySelector('form')!.dispatchEvent(new Event('submit'));
        await fixture.whenStable();
      },
    };
  }

  it('does not call the API with an incomplete form and says what is missing', async () => {
    const page = await render();
    const sent = vi.fn();
    api.login.mockReturnValue(new Observable(sent));
    page.fill('email', 'not-an-address');
    await page.submit();
    expect(sent).not.toHaveBeenCalled();
    expect(page.element.textContent).toContain('Enter an address like name@example.com.');
    expect(page.element.textContent).toContain('This is needed.');
  });

  it('signs in and returns to the page the person wanted', async () => {
    const page = await render();
    api.login.mockReturnValue(of(undefined));
    const go = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    page.fixture.componentRef.setInput('returnUrl', '/deals');
    page.fill('email', 'maya@example.com');
    page.fill('password', 'a long password');
    await page.submit();
    expect(api.login).toHaveBeenCalledWith('maya@example.com', 'a long password', false);
    expect(go).toHaveBeenCalledWith('/deals');
  });

  it('shows why signing in failed', async () => {
    const page = await render();
    api.login.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 401, error: { title: 'Email or password is wrong.' } })));
    page.fill('email', 'maya@example.com');
    page.fill('password', 'wrong password');
    await page.submit();
    expect(page.element.textContent).toContain('Email or password is wrong.');
  });
});
