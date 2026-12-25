import { Routes } from '@angular/router';
import { guestGuard, memberGuard, permissionGuard, signedInGuard } from './core/auth/guards';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'overview' },
  {
    path: '',
    loadComponent: () => import('./features/auth/auth-layout').then((m) => m.AuthLayout),
    children: [
      {
        path: 'login',
        title: 'Sign in',
        canActivate: [guestGuard],
        loadComponent: () => import('./features/auth/login').then((m) => m.Login),
      },
      {
        path: 'register',
        title: 'Create your organization',
        canActivate: [guestGuard],
        loadComponent: () => import('./features/auth/register').then((m) => m.RegisterPage),
      },
      {
        path: 'forgot-password',
        title: 'Reset your password',
        loadComponent: () => import('./features/auth/forgot-password').then((m) => m.ForgotPassword),
      },
      {
        path: 'reset-password',
        title: 'Choose a new password',
        loadComponent: () => import('./features/auth/reset-password').then((m) => m.ResetPassword),
      },
      {
        path: 'verify-email',
        title: 'Confirm your email',
        loadComponent: () => import('./features/auth/verify-email').then((m) => m.VerifyEmail),
      },
      {
        path: 'accept-invitation',
        title: 'Join an organization',
        loadComponent: () => import('./features/auth/accept-invitation').then((m) => m.AcceptInvitation),
      },
      {
        path: 'onboarding',
        title: 'Set up an organization',
        canActivate: [signedInGuard],
        loadComponent: () => import('./features/auth/onboarding').then((m) => m.Onboarding),
      },
    ],
  },
  {
    path: '',
    loadComponent: () => import('./core/layout/shell').then((m) => m.Shell),
    canActivate: [memberGuard],
    children: [
      { path: 'overview', title: 'Overview', loadComponent: () => import('./features/dashboard/dashboard').then((m) => m.DashboardPage) },
      {
        path: 'leads',
        canActivate: [permissionGuard('ViewOwnLeads', 'ViewAllLeads')],
        children: [
          { path: '', title: 'Leads', loadComponent: () => import('./features/leads/lead-list').then((m) => m.LeadList) },
          {
            path: 'new',
            title: 'New lead',
            data: { parent: { label: 'Leads', path: '/leads' } },
            canActivate: [permissionGuard('CreateLead')],
            loadComponent: () => import('./features/leads/lead-form').then((m) => m.LeadForm),
          },
          {
            path: ':id',
            title: 'Lead',
            data: { parent: { label: 'Leads', path: '/leads' } },
            loadComponent: () => import('./features/leads/lead-detail').then((m) => m.LeadDetail),
          },
          {
            path: ':id/edit',
            title: 'Edit lead',
            data: { parent: { label: 'Leads', path: '/leads' } },
            canActivate: [permissionGuard('UpdateLead')],
            loadComponent: () => import('./features/leads/lead-form').then((m) => m.LeadForm),
          },
        ],
      },
      {
        path: 'contacts',
        canActivate: [permissionGuard('ViewCustomers')],
        children: [
          { path: '', title: 'Contacts', loadComponent: () => import('./features/contacts/contact-list').then((m) => m.ContactList) },
          {
            path: ':id',
            title: 'Contact',
            data: { parent: { label: 'Contacts', path: '/contacts' } },
            loadComponent: () => import('./features/contacts/contact-detail').then((m) => m.ContactDetail),
          },
        ],
      },
      {
        path: 'companies',
        canActivate: [permissionGuard('ViewCustomers')],
        children: [
          { path: '', title: 'Companies', loadComponent: () => import('./features/companies/company-list').then((m) => m.CompanyList) },
          {
            path: ':id',
            title: 'Company',
            data: { parent: { label: 'Companies', path: '/companies' } },
            loadComponent: () => import('./features/companies/company-detail').then((m) => m.CompanyDetail),
          },
        ],
      },
      {
        path: 'deals',
        canActivate: [permissionGuard('ViewOwnDeals', 'ViewAllDeals')],
        children: [
          { path: '', title: 'Deals', loadComponent: () => import('./features/deals/deal-list').then((m) => m.DealList) },
          {
            path: ':id',
            title: 'Deal',
            data: { parent: { label: 'Deals', path: '/deals' } },
            loadComponent: () => import('./features/deals/deal-detail').then((m) => m.DealDetail),
          },
        ],
      },
      {
        path: 'pipeline',
        title: 'Sales pipeline',
        canActivate: [permissionGuard('ViewOwnDeals', 'ViewAllDeals')],
        loadComponent: () => import('./features/pipeline/board').then((m) => m.PipelineBoard),
      },
      {
        path: 'activities',
        title: 'Activities',
        loadComponent: () => import('./features/activities/activity-page').then((m) => m.ActivityPage),
      },
      { path: 'tasks', title: 'Tasks', loadComponent: () => import('./features/tasks/task-page').then((m) => m.TaskPage) },
      {
        path: 'notifications',
        title: 'Notifications',
        loadComponent: () => import('./features/notifications/notification-page').then((m) => m.NotificationPage),
      },
      {
        path: 'reports',
        title: 'Reports',
        canActivate: [permissionGuard('ViewReports')],
        loadComponent: () => import('./features/reports/report-page').then((m) => m.ReportPage),
      },
      {
        path: 'automation',
        title: 'Automation',
        canActivate: [permissionGuard('ManageWorkflows')],
        loadComponent: () => import('./features/automation/workflow-list').then((m) => m.WorkflowList),
      },
      {
        path: 'team',
        title: 'Team management',
        canActivate: [permissionGuard('ManageUsers', 'ManageTeams')],
        loadComponent: () => import('./features/team/team-page').then((m) => m.TeamPage),
      },
      {
        path: 'settings',
        title: 'Settings',
        canActivate: [permissionGuard('ManageOrganization', 'ManagePipelines', 'ViewAuditLog')],
        loadComponent: () => import('./features/settings/settings-page').then((m) => m.SettingsPage),
      },
      { path: 'profile', title: 'Your profile', loadComponent: () => import('./features/profile/profile-page').then((m) => m.ProfilePage) },
      { path: 'no-access', title: 'No access', loadComponent: () => import('./features/errors/no-access').then((m) => m.NoAccess) },
      { path: '**', title: 'Page not found', loadComponent: () => import('./features/errors/not-found').then((m) => m.NotFound) },
    ],
  },
];
