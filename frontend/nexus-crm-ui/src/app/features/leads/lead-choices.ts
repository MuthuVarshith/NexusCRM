import type { LeadSource, LeadStatus } from '../../core/api/models';

export const LEAD_STATUSES: readonly LeadStatus[] = ['New', 'Contacted', 'Qualified', 'Unqualified', 'Converted'];

export const LEAD_SOURCES: readonly LeadSource[] = [
  'Website',
  'Referral',
  'ColdCall',
  'EmailCampaign',
  'SocialMedia',
  'Event',
  'Partner',
  'Advertisement',
  'Import',
  'Other',
];
