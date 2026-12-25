import { Component, inject, input, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthApi } from '../../core/api/auth.api';
import { SessionStore } from '../../core/auth/session.store';
import { ApiError } from '../../core/http/api-error';

@Component({
  imports: [RouterLink],
  template: `
    @switch (state()) {
      @case ('working') {
        <h1>Confirming your email</h1>
        <p class="lead" role="status">One moment.</p>
      }
      @case ('done') {
        <h1>Email confirmed</h1>
        <p class="lead">You can now invite colleagues to your organization.</p>
        <a class="btn primary wide" routerLink="/">Continue</a>
      }
      @default {
        <h1>This link did not work</h1>
        <p class="lead" role="alert">{{ problem() }}</p>
        <a class="btn wide" routerLink="/">Continue to NexusCRM</a>
      }
    }
  `,
  styleUrl: './_auth.scss',
})
export class VerifyEmail implements OnInit {
  readonly user = input<string>();
  readonly token = input<string>();
  private readonly api = inject(AuthApi);
  private readonly session = inject(SessionStore);
  protected readonly state = signal<'working' | 'done' | 'failed'>('working');
  protected readonly problem = signal('The link is incomplete. Sign in and ask for a new one.');

  async ngOnInit(): Promise<void> {
    const [user, token] = [this.user(), this.token()];
    if (!user || !token) return this.state.set('failed');
    try {
      await firstValueFrom(this.api.verifyEmail(user, token));
      await this.session.refresh();
      this.state.set('done');
    } catch (error) {
      this.problem.set(ApiError.from(error).message);
      this.state.set('failed');
    }
  }
}
