import type { Permission } from '../api/models';

export interface NavItem {
  label: string;
  path: string;
  icon: string;
  needs?: Permission[];
}

export const NAVIGATION: NavItem[] = [
  { label: 'Overview', path: '/overview', icon: 'gauge' },
  { label: 'Leads', path: '/leads', icon: 'target', needs: ['ViewOwnLeads', 'ViewAllLeads'] },
  { label: 'Contacts', path: '/contacts', icon: 'contact', needs: ['ViewCustomers'] },
  { label: 'Companies', path: '/companies', icon: 'building-2', needs: ['ViewCustomers'] },
  { label: 'Deals', path: '/deals', icon: 'handshake', needs: ['ViewOwnDeals', 'ViewAllDeals'] },
  { label: 'Sales pipeline', path: '/pipeline', icon: 'kanban', needs: ['ViewOwnDeals', 'ViewAllDeals'] },
  { label: 'Activities', path: '/activities', icon: 'activity' },
  { label: 'Tasks', path: '/tasks', icon: 'square-check' },
  { label: 'Reports', path: '/reports', icon: 'chart-column', needs: ['ViewReports'] },
  { label: 'Automation', path: '/automation', icon: 'workflow', needs: ['ManageWorkflows'] },
  { label: 'Team management', path: '/team', icon: 'users', needs: ['ManageUsers', 'ManageTeams'] },
  { label: 'Settings', path: '/settings', icon: 'settings', needs: ['ManageOrganization', 'ManagePipelines', 'ViewAuditLog'] },
];
