import { Component, computed, DestroyRef, ElementRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatTooltipModule } from '@angular/material/tooltip';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter } from 'rxjs';
import { Icon } from '../../shared/ui/icon';
import { AuthApi } from '../api/auth.api';
import { SessionStore } from '../auth/session.store';
import { NotificationStore } from '../services/notification.store';
import { PageTitle } from '../services/page-title.service';
import { ToastService } from '../services/toast.service';
import { GlobalSearch } from './global-search';
import { Logo } from './logo';
import { NAVIGATION } from './navigation';
import { NotificationMenu } from './notification-menu';
import { OrganizationMenu } from './organization-menu';
import { UserMenu } from './user-menu';

const COLLAPSED = 'nexus-sidebar-collapsed';

@Component({
  selector: 'app-shell',
  imports: [
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    MatTooltipModule,
    GlobalSearch,
    Icon,
    Logo,
    NotificationMenu,
    OrganizationMenu,
    UserMenu,
  ],
  templateUrl: './shell.html',
  styleUrl: './shell.scss',
  host: { '(document:keydown.escape)': 'menuOpen.set(false)' },
})
export class Shell {
  private readonly router = inject(Router);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly auth = inject(AuthApi);
  private readonly toast = inject(ToastService);
  protected readonly session = inject(SessionStore);
  protected readonly title = inject(PageTitle);
  protected readonly collapsed = signal(localStorage.getItem(COLLAPSED) === 'true');
  protected readonly menuOpen = signal(false);
  protected readonly resent = signal(false);
  protected readonly parent = signal<{ label: string; path: string } | null>(null);
  protected readonly navigation = computed(() => NAVIGATION.filter((item) => !item.needs || this.session.can(...item.needs)));

  constructor() {
    const notifications = inject(NotificationStore);
    void notifications.start();
    inject(DestroyRef).onDestroy(() => void notifications.stop());

    this.readParent();
    this.router.events
      .pipe(
        filter((event) => event instanceof NavigationEnd),
        takeUntilDestroyed(),
      )
      .subscribe(() => this.readParent());
  }

  protected toggle(): void {
    this.collapsed.update((value) => !value);
    localStorage.setItem(COLLAPSED, String(this.collapsed()));
  }

  protected skip(event: Event): void {
    event.preventDefault();
    this.host.nativeElement.querySelector<HTMLElement>('#content')?.focus();
  }

  protected resend(): void {
    this.auth.resendVerification().subscribe({
      next: () => {
        this.resent.set(true);
        this.toast.done('We sent the link again.');
      },
      error: (error: unknown) => this.toast.failed(error),
    });
  }

  private readParent(): void {
    let route = this.router.routerState.snapshot.root;
    while (route.firstChild) route = route.firstChild;
    this.parent.set(route.data['parent'] ?? null);
    this.host.nativeElement.querySelector('#content')?.scrollTo({ top: 0 });
  }
}
