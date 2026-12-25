import { Component, computed, inject, linkedSignal, signal } from '@angular/core';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { firstValueFrom } from 'rxjs';
import type { Permission, TenantRole } from '../../core/api/models';
import { OrganizationApi } from '../../core/api/organization.api';
import { SessionStore } from '../../core/auth/session.store';
import { ToastService } from '../../core/services/toast.service';
import { HumanizePipe } from '../../shared/pipes/labels';
import { ResourceView } from '../../shared/ui/resource-view';
import { PERMISSION_GROUPS } from './roles';
import { load } from '../../shared/ui/load';

/** What each role may do. Changes apply to everybody with the role on their next click. */
@Component({
  selector: 'app-role-editor',
  imports: [MatCheckboxModule, HumanizePipe, ResourceView],
  template: `
    <app-resource class="page-body" [of]="roles" [rows]="8">
      <div class="tabs" role="group" aria-label="Role">
        @for (role of roles.value(); track role.role) {
          <button
            type="button"
            class="btn small"
            [class.primary]="role.role === selected()"
            [attr.aria-pressed]="role.role === selected()"
            (click)="selected.set(role.role)"
          >
            {{ role.role | humanize }}
          </button>
        }
      </div>
      @if (!editable()) {
        <p class="muted">
          {{
            selected() === 'Owner'
              ? 'Owners can always do everything, so that nobody gets locked out.'
              : 'You can see this role but not change it.'
          }}
        </p>
      }
      <div class="groups">
        @for (group of groups; track group.name) {
          <fieldset [disabled]="!editable()">
            <legend>{{ group.name }}</legend>
            @for (permission of group.items; track permission.name) {
              <mat-checkbox
                [checked]="draft().has(permission.name)"
                [disabled]="!editable()"
                (change)="toggle(permission.name, $event.checked)"
                >{{ permission.label }}</mat-checkbox
              >
            }
          </fieldset>
        }
      </div>
      @if (dirty()) {
        <footer>
          <button type="button" class="btn primary" [disabled]="saving()" (click)="save()">
            Save changes to {{ selected() | humanize }}
          </button>
          <button type="button" class="btn" (click)="roles.reload()">Discard</button>
        </footer>
      }
    </app-resource>
  `,
  styles: `
    :host {
      display: block;
      padding-top: 18px;
    }
    .tabs {
      display: flex;
      flex-wrap: wrap;
      gap: 6px;
      margin-bottom: 14px;
    }
    .groups {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(260px, 1fr));
      gap: 24px;
      margin-top: 12px;
    }
    fieldset {
      min-width: 0;
      margin: 0;
      padding: 0;
      border: 0;
    }
    legend {
      padding: 0;
      font-weight: 600;
    }
    mat-checkbox {
      display: block;
    }
    footer {
      display: flex;
      gap: 8px;
      margin-top: 22px;
    }
  `,
})
export class RoleEditor {
  private readonly api = inject(OrganizationApi);
  private readonly toast = inject(ToastService);
  private readonly session = inject(SessionStore);
  protected readonly groups = PERMISSION_GROUPS.map((group) => ({
    name: group.name,
    items: Object.entries(group.permissions).map(([name, label]) => ({ name: name as Permission, label })),
  }));
  protected readonly roles = load({ stream: () => this.api.roles() });
  protected readonly selected = signal<TenantRole>('SalesRepresentative');
  protected readonly saving = signal(false);
  private readonly saved = computed(() => (this.roles.hasValue() ? this.roles.value().find((r) => r.role === this.selected()) : undefined));
  protected readonly editable = computed(() => (this.saved()?.isEditable ?? false) && this.session.can('ManageOrganization'));
  protected readonly draft = linkedSignal<ReadonlySet<Permission>>(() => new Set(this.saved()?.permissions));
  protected readonly dirty = computed(() => {
    const before = new Set(this.saved()?.permissions);
    return before.symmetricDifference(this.draft()).size > 0;
  });

  protected toggle(permission: Permission, on: boolean): void {
    const next = new Set(this.draft());
    if (on) next.add(permission);
    else next.delete(permission);
    this.draft.set(next);
  }

  protected async save(): Promise<void> {
    this.saving.set(true);
    try {
      await firstValueFrom(this.api.updateRole(this.selected(), [...this.draft()]));
      this.toast.done('Role saved.');
      this.roles.reload();
    } catch (error) {
      this.toast.failed(error);
    } finally {
      this.saving.set(false);
    }
  }
}
