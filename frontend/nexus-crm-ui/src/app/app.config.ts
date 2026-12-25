import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { ApplicationConfig, inject, provideAppInitializer, provideBrowserGlobalErrorListeners } from '@angular/core';
import { MAT_FORM_FIELD_DEFAULT_OPTIONS } from '@angular/material/form-field';
import { provideRouter, TitleStrategy, withComponentInputBinding, withInMemoryScrolling } from '@angular/router';
import { provideLucideIcons } from '@lucide/angular';
import { routes } from './app.routes';
import { SessionStore } from './core/auth/session.store';
import { sessionInterceptor } from './core/http/session.interceptor';
import { PageTitle } from './core/services/page-title.service';
import { ICONS } from './shared/ui/icons';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    // Angular's built-in antiforgery support sends the XSRF-TOKEN cookie back as X-XSRF-TOKEN.
    provideHttpClient(withInterceptors([sessionInterceptor])),
    provideRouter(routes, withComponentInputBinding(), withInMemoryScrolling({ scrollPositionRestoration: 'top' })),
    { provide: TitleStrategy, useExisting: PageTitle },
    // Guards need to know who is signed in. When the API is down, the sign-in screen says so.
    provideAppInitializer(() =>
      inject(SessionStore)
        .refresh()
        .catch(() => undefined),
    ),
    provideLucideIcons(...ICONS),
    { provide: MAT_FORM_FIELD_DEFAULT_OPTIONS, useValue: { appearance: 'outline', subscriptSizing: 'dynamic' } },
  ],
};
