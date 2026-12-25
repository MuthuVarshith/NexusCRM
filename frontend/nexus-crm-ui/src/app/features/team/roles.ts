import type { Permission, TenantRole } from '../../core/api/models';

export const ROLES: readonly TenantRole[] = ['Owner', 'Admin', 'SalesManager', 'SalesRepresentative', 'SupportAgent'];

/** Mirrors the API's rule that nobody hands out more than they have. */
export function assignableRoles(own: TenantRole): TenantRole[] {
  if (own === 'Owner') return [...ROLES];
  return ROLES.slice(ROLES.indexOf(own) + (own === 'Admin' ? 0 : 1));
}

/** Permissions in the groups people think in. Every permission must appear exactly once. */
export const PERMISSION_GROUPS: { name: string; permissions: Partial<Record<Permission, string>> }[] = [
  {
    name: 'Leads',
    permissions: {
      ViewOwnLeads: 'See own leads',
      ViewAllLeads: 'See all leads',
      CreateLead: 'Create leads',
      UpdateLead: 'Edit and convert leads',
      DeleteLead: 'Archive leads',
      AssignLead: 'Assign leads to others',
      ImportLeads: 'Import leads',
    },
  },
  {
    name: 'Contacts and companies',
    permissions: {
      ViewCustomers: 'See contacts and companies',
      CreateCustomer: 'Create them',
      UpdateCustomer: 'Edit them',
      DeleteCustomer: 'Archive them',
    },
  },
  {
    name: 'Deals',
    permissions: {
      ViewOwnDeals: 'See own deals',
      ViewAllDeals: 'See all deals',
      CreateDeal: 'Create deals',
      UpdateDeal: 'Edit and move deals',
      DeleteDeal: 'Archive deals',
      AssignDeal: 'Assign deals to others',
      ManagePipelines: 'Set up pipelines and stages',
    },
  },
  {
    name: 'Work',
    permissions: {
      LogActivities: 'Log activities and notes',
      ManageTasks: 'Create and complete tasks',
      ViewAllTasks: "See everybody's tasks",
    },
  },
  {
    name: 'Insight and data',
    permissions: { ViewReports: 'See reports', ExportCustomerData: 'Export data', ViewAuditLog: 'See the audit log' },
  },
  {
    name: 'Administration',
    permissions: {
      ManageUsers: 'Invite and manage people',
      ManageTeams: 'Manage teams',
      ManageWorkflows: 'Manage automation',
      ManageOrganization: 'Change organization settings',
    },
  },
];
