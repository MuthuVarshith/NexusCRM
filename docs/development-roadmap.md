# Development roadmap

## Done

| Phase | Result |
| --- | --- |
| 0. Foundation | Solution, database, Docker, logging, error handling, health checks, CI |
| 1. Identity and tenancy | Accounts, sessions, organizations, invitations, roles, four isolation layers |
| 2. Core CRM | Leads with import and conversion, contacts, companies, tags, audit history |
| 3. Sales | Deals, pipelines, drag-and-drop board, currencies |
| 4. Work and insight | Activities, notes, tasks, reminders, live notifications, search, dashboard, eight reports |
| 5. Automation | Triggers, conditions, actions, history, retries, starter workflows |
| 6. Production readiness | Container images, end-to-end and accessibility tests, security review, documentation |

## Next: phase 7, AI assistance

Started only on request, because it needs a provider, a budget and a decision about which data may leave the system. In
order of value for the effort:

1. Summary of a record's timeline before a call.
2. Draft of a follow-up email, sent by a person.
3. Lead score suggestion with its reasons.
4. Questions in plain language, answered through the existing report API.

Rules for all of them: the assistant acts as the signed-in member through the same services, so it can see and change only
what that member can. It never runs SQL. Changes need confirmation and appear in the audit log. Text from leads and emails
is treated as data, not as instructions. Organizations switch it on themselves and have a usage limit.

## Later

- Two-factor sign-in and single sign-on
- Email and calendar synchronization
- Custom fields
- Data erasure and retention settings
- Webhooks and API keys for integrations
- Translations. Dates and money already follow the browser's language; texts are English only.

## Assumptions made while building

- One reporting currency per organization, fixed once deals exist.
- Exchange rates are entered by hand.
- Files cannot be attached to records.
- Contacts and companies are visible to everyone in an organization whose role includes them. Only leads and deals are
  limited to their owner.
- Reminders and automation run within seconds, not instantly.
