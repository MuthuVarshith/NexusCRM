import { Component, inject } from '@angular/core';
import { MatTabsModule } from '@angular/material/tabs';
import { SessionStore } from '../../core/auth/session.store';
import { PageHeader } from '../../shared/ui/bits';
import { AuditLog } from './audit-log';
import { OrganizationForm } from './organization-form';
import { PipelineSettings } from './pipeline-settings';

@Component({
  imports: [MatTabsModule, AuditLog, OrganizationForm, PageHeader, PipelineSettings],
  template: `
    <app-page-header title="Settings" [subtitle]="session.organization()?.name" />
    <mat-tab-group animationDuration="0" mat-stretch-tabs="false">
      @if (session.can('ManageOrganization')) {
        <mat-tab label="Organization"><app-organization-form class="page-body" /></mat-tab>
      }
      @if (session.can('ManagePipelines')) {
        <mat-tab label="Pipelines"
          ><ng-template matTabContent><app-pipeline-settings class="page-body" /></ng-template
        ></mat-tab>
      }
      @if (session.can('ViewAuditLog')) {
        <mat-tab label="Audit log"
          ><ng-template matTabContent><app-audit-log /></ng-template
        ></mat-tab>
      }
    </mat-tab-group>
  `,
  styles: `
    .page-body {
      display: block;
      padding-top: 24px;
    }
  `,
})
export class SettingsPage {
  protected readonly session = inject(SessionStore);
}
