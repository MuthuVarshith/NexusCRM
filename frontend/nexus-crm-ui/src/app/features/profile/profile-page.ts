import { Component } from '@angular/core';
import { PageHeader } from '../../shared/ui/bits';
import { PasswordForm } from './password-form';
import { ProfileForm } from './profile-form';
import { SessionList } from './session-list';

@Component({
  imports: [PageHeader, PasswordForm, ProfileForm, SessionList],
  template: `
    <app-page-header title="Your profile" subtitle="These details are the same in every organization you belong to." />
    <div class="page-body">
      <section>
        <h2>About you</h2>
        <app-profile-form />
      </section>
      <section>
        <h2>Password</h2>
        <app-password-form />
      </section>
      <section>
        <h2>Signed-in devices</h2>
        <app-session-list />
      </section>
    </div>
  `,
  styles: `
    section {
      display: grid;
      grid-template-columns: 220px minmax(0, 520px);
      gap: 24px;
      padding: 26px 0;
      border-top: 1px solid var(--line);
    }
    @media (max-width: 800px) {
      section {
        grid-template-columns: minmax(0, 1fr);
      }
    }
  `,
})
export class ProfilePage {}
