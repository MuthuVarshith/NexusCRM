import { Component, inject, input } from '@angular/core';
import { MatMenuModule } from '@angular/material/menu';
import { RouterLink } from '@angular/router';
import { HumanizePipe } from '../../shared/pipes/labels';
import { Avatar } from '../../shared/ui/bits';
import { Icon } from '../../shared/ui/icon';
import { SessionStore } from '../auth/session.store';
import { ToastService } from '../services/toast.service';

@Component({
  selector: 'app-organization-menu',
  imports: [MatMenuModule, RouterLink, Avatar, Icon, HumanizePipe],
  template: `
    @if (session.organization(); as current) {
      <button type="button" class="trigger" [matMenuTriggerFor]="menu">
        <app-avatar [name]="current.name" [size]="30" />
        @if (!collapsed()) {
          <span class="text"
            ><strong>{{ current.name }}</strong
            ><small>{{ current.role | humanize }}</small></span
          >
          <app-icon name="chevrons-up-down" [size]="16" />
        }
        <span class="visually-hidden">{{ collapsed() ? current.name : '' }}, switch organization</span>
      </button>
      <mat-menu #menu="matMenu">
        @for (organization of session.user()!.organizations; track organization.id) {
          <button mat-menu-item [disabled]="organization.id === current.id" (click)="switchTo(organization.id)">
            <span class="option">
              <app-avatar [name]="organization.name" [size]="24" />
              {{ organization.name }}
              @if (organization.id === current.id) {
                <app-icon name="check" [size]="16" />
              }
            </span>
          </button>
        }
        <a mat-menu-item routerLink="/onboarding"
          ><span class="option"><app-icon name="plus" [size]="16" /> New organization</span></a
        >
      </mat-menu>
    }
  `,
  styles: `
    .trigger {
      display: flex;
      align-items: center;
      gap: 10px;
      width: 100%;
      padding: 7px;
      border: 1px solid transparent;
      border-radius: 10px;
      background: none;
      text-align: left;
      cursor: pointer;
    }
    .trigger:hover {
      background: color-mix(in srgb, var(--sheet) 60%, transparent);
    }
    .text {
      flex: 1;
      min-width: 0;
      line-height: 1.25;
    }
    strong,
    small {
      display: block;
      overflow: hidden;
      text-overflow: ellipsis;
      white-space: nowrap;
    }
    strong {
      font-size: 0.875rem;
      font-weight: 600;
    }
    small {
      color: var(--ink-2);
      font-size: 0.75rem;
    }
    .option {
      display: flex;
      align-items: center;
      gap: 10px;
      font-size: 0.875rem;
    }
  `,
})
export class OrganizationMenu {
  readonly collapsed = input(false);
  protected readonly session = inject(SessionStore);
  private readonly toast = inject(ToastService);

  protected switchTo(id: string): void {
    this.session.switchOrganization(id).catch((error: unknown) => this.toast.failed(error));
  }
}
