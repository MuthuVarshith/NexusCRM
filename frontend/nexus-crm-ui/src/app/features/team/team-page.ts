import { DatePipe } from '@angular/common';
import { Component, inject } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { MatTabsModule } from '@angular/material/tabs';
import { firstValueFrom, Observable } from 'rxjs';
import type { Invitation, Member, Team, TenantRole } from '../../core/api/models';
import { OrganizationApi } from '../../core/api/organization.api';
import { SessionStore } from '../../core/auth/session.store';
import { DirectoryService } from '../../core/services/directory.service';
import { ToastService } from '../../core/services/toast.service';
import { AgoPipe } from '../../shared/pipes/format.pipes';
import { humanize, HumanizePipe } from '../../shared/pipes/labels';
import { Avatar, Badge, EmptyState, PageHeader } from '../../shared/ui/bits';
import { ConfirmService } from '../../shared/ui/confirm';
import { enumOptions, Filter } from '../../shared/ui/filters';
import { Icon } from '../../shared/ui/icon';
import { ResourceView } from '../../shared/ui/resource-view';
import { InviteDialog } from './invite-dialog';
import { RoleEditor } from './role-editor';
import { assignableRoles } from './roles';
import { TeamDialog } from './team-dialog';
import { load } from '../../shared/ui/load';

@Component({
  imports: [DatePipe, MatTabsModule, AgoPipe, Avatar, Badge, EmptyState, Filter, HumanizePipe, Icon, PageHeader, ResourceView, RoleEditor],
  templateUrl: './team-page.html',
  styles: `
    .person {
      display: flex;
      align-items: center;
      gap: 11px;
    }
    .inactive .person {
      opacity: 0.55;
    }
    .invitations {
      margin-top: 28px;
    }
    ul {
      max-width: 860px;
    }
    li {
      display: flex;
      align-items: center;
      gap: 10px;
      padding: 14px 0;
      border-bottom: 1px solid var(--line);
    }
    .grow,
    .invitations li span {
      flex: 1;
    }
    .people {
      display: flex;
      flex-wrap: wrap;
      gap: 6px 16px;
      margin-top: 8px;
      font-size: 0.875rem;
    }
    .people span {
      display: inline-flex;
      align-items: center;
      gap: 7px;
    }
  `,
})
export class TeamPage {
  private readonly api = inject(OrganizationApi);
  private readonly dialog = inject(MatDialog);
  private readonly confirm = inject(ConfirmService);
  private readonly toast = inject(ToastService);
  private readonly directory = inject(DirectoryService);
  protected readonly session = inject(SessionStore);
  protected readonly members = load({ stream: () => this.api.members() });
  protected readonly teams = load({ stream: () => this.api.teams() });
  protected readonly invitations = load({
    params: () => (this.session.can('ManageUsers') ? {} : undefined),
    stream: () => this.api.invitations(),
  });

  protected rolesFor(member: Member) {
    return enumOptions(assignableRoles(this.session.organization()!.role).filter((role) => role !== member.role));
  }

  protected setRole(member: Member, role: TenantRole): Promise<void> {
    return this.attempt(this.api.updateMember(member.userId, role, true), `${member.name} is now ${humanize(role).toLowerCase()}.`);
  }

  protected async setActive(member: Member, isActive: boolean): Promise<void> {
    if (!isActive) {
      const confirmed = await this.confirm.ask({
        title: `Deactivate ${member.name}?`,
        text: 'They lose access to this organization at once. Their records stay and can be assigned to others.',
        action: 'Deactivate',
        danger: true,
      });
      if (!confirmed) return;
    }
    await this.attempt(
      this.api.updateMember(member.userId, member.role, isActive),
      `${member.name} is ${isActive ? 'active again' : 'deactivated'}.`,
    );
  }

  protected async invite(): Promise<void> {
    const email = await InviteDialog.open(this.dialog);
    if (!email) return;
    this.toast.done(`Invitation sent to ${email}.`);
    this.invitations.reload();
  }

  protected async revoke(invitation: Invitation): Promise<void> {
    await this.attempt(this.api.revokeInvitation(invitation.id), 'Invitation withdrawn.');
  }

  protected async editTeam(team?: Team): Promise<void> {
    if (await TeamDialog.open(this.dialog, team)) {
      this.toast.done('Team saved.');
      this.reload();
    }
  }

  protected async removeTeam(team: Team): Promise<void> {
    const confirmed = await this.confirm.ask({
      title: `Delete ${team.name}?`,
      text: 'Its members stay in the organization.',
      action: 'Delete team',
      danger: true,
    });
    if (confirmed) await this.attempt(this.api.removeTeam(team.id), 'Team deleted.');
  }

  private async attempt(request: Observable<void>, message: string): Promise<void> {
    try {
      await firstValueFrom(request);
      this.toast.done(message);
    } catch (error) {
      this.toast.failed(error);
    }
    this.reload();
  }

  private reload(): void {
    this.directory.reset();
    this.members.reload();
    this.teams.reload();
    this.invitations.reload();
  }
}
