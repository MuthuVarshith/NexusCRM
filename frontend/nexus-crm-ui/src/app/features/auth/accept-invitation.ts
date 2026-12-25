import { Component, computed, inject, input } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AuthApi } from '../../core/api/auth.api';
import { SessionStore } from '../../core/auth/session.store';
import { ToastService } from '../../core/services/toast.service';
import { TextField } from '../../shared/forms/fields';
import { createSaver } from '../../shared/forms/save';
import { HumanizePipe } from '../../shared/pipes/labels';
import { ResourceView } from '../../shared/ui/resource-view';
import { FormMessage } from './form-message';
import { load } from '../../shared/ui/load';

@Component({
  imports: [ReactiveFormsModule, RouterLink, TextField, FormMessage, HumanizePipe, ResourceView],
  template: `
    <app-resource [of]="preview" [rows]="4">
      @if (preview.value(); as invitation) {
        <h1>Join {{ invitation.organizationName }}</h1>
        <p class="lead">{{ invitation.invitedBy }} invited {{ invitation.email }} as {{ invitation.role | humanize }}.</p>
        <app-form-message [text]="saver.error()" />
        @if (!invitation.hasAccount) {
          <form [formGroup]="form" (ngSubmit)="join()">
            <div class="pair">
              <app-text-field label="First name" autocomplete="given-name" [control]="form.controls.firstName" />
              <app-text-field label="Last name" autocomplete="family-name" [control]="form.controls.lastName" />
            </div>
            <app-text-field
              label="Choose a password"
              type="password"
              autocomplete="new-password"
              hint="At least 10 characters"
              [control]="form.controls.password"
            />
            <button type="submit" class="btn primary wide" [disabled]="saver.saving()">Join organization</button>
          </form>
        } @else if (isInvitee()) {
          <button type="button" class="btn primary wide" (click)="joinExisting()">Join organization</button>
        } @else {
          <p class="info">This address already has an account. Sign in with it to accept.</p>
          @if (session.user()) {
            <button type="button" class="btn wide" (click)="signOut()">Sign out {{ session.user()!.email }}</button>
          } @else {
            <a class="btn primary wide" routerLink="/login" [queryParams]="{ returnUrl: '/accept-invitation?token=' + token() }">Sign in</a>
          }
        }
      }
    </app-resource>
  `,
  styleUrl: './_auth.scss',
})
export class AcceptInvitation {
  readonly token = input<string>('');
  protected readonly session = inject(SessionStore);
  private readonly api = inject(AuthApi);
  private readonly toast = inject(ToastService);
  protected readonly preview = load({ params: () => this.token(), stream: ({ params }) => this.api.invitation(params) });
  protected readonly isInvitee = computed(
    () => this.preview.hasValue() && this.session.user()?.email.toLowerCase() === this.preview.value().email.toLowerCase(),
  );
  protected readonly form = inject(NonNullableFormBuilder).group({
    firstName: ['', [Validators.required, Validators.maxLength(100)]],
    lastName: ['', [Validators.required, Validators.maxLength(100)]],
    password: ['', [Validators.required, Validators.minLength(10)]],
  });
  protected readonly saver = createSaver(this.form);

  protected async join(): Promise<void> {
    if (await this.saver.run(this.api.acceptInvitation({ token: this.token(), ...this.form.getRawValue() }))) this.session.startOver('/');
  }

  protected joinExisting(): void {
    this.api.acceptInvitation({ token: this.token(), firstName: null, lastName: null, password: null }).subscribe({
      next: () => this.session.startOver('/'),
      error: (error: unknown) => this.toast.failed(error),
    });
  }

  protected signOut(): void {
    this.api.logout().subscribe(() => this.session.startOver(`/accept-invitation?token=${encodeURIComponent(this.token())}`));
  }
}
