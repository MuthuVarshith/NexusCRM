# Database design

PostgreSQL 19, managed with EF Core migrations. Names are snake_case. Keys are version 7 UUIDs, which are hard to guess
and still sort by creation time, so indexes stay compact.

## Entities

Tables below the first group carry `tenant_id`. The diagram leaves out those columns and links to keep it readable.

```mermaid
erDiagram
  users ||--o{ user_sessions : "signs in with"
  users ||--o{ tenant_memberships : has
  tenants ||--o{ tenant_memberships : has
  tenants ||--o{ invitations : sends
  tenants ||--o{ role_permission_overrides : adjusts
  tenants ||--o{ teams : has
  teams ||--o{ team_members : has
  tenant_memberships ||--o{ team_members : "joins"

  tenant_memberships ||--o{ leads : owns
  tenant_memberships ||--o{ contacts : owns
  tenant_memberships ||--o{ companies : owns
  tenant_memberships ||--o{ deals : owns

  companies ||--o{ contacts : employs
  contacts ||--o{ contact_tags : ""
  tags ||--o{ contact_tags : ""
  companies |o--o{ deals : buys
  contacts |o--o{ deals : "main contact"
  leads |o--o| contacts : "converts into"

  pipelines ||--|{ pipeline_stages : has
  pipeline_stages ||--o{ deals : contains
  deals ||--o{ deal_stage_history : "moves through"

  leads |o--o{ activities : about
  contacts |o--o{ activities : about
  companies |o--o{ activities : about
  deals |o--o{ activities : about
  deals |o--o{ notes : about
  deals |o--o{ tasks : about
  tenant_memberships ||--o{ tasks : "is assigned"
  tenant_memberships ||--o{ notifications : receives

  workflows ||--o{ workflow_executions : runs
  outbox_events ||--o{ workflow_executions : triggers

  tenants {
    uuid id PK
    text name
    text slug UK
    text currency
    text time_zone
  }
  tenant_memberships {
    uuid user_id FK
    text role
    bool is_active
  }
  leads {
    uuid id PK
    text status
    int score
    uuid owner_id FK
    timestamptz converted_at
  }
  deals {
    uuid id PK
    numeric value
    text currency
    numeric exchange_rate
    numeric base_value
    text status
    numeric board_position
  }
  workflows {
    uuid id PK
    text trigger
    jsonb conditions
    jsonb actions
  }
```

Notes and tasks link to leads, contacts, companies and deals the same way activities do. `audit_logs`, `email_messages`
and `data_protection_keys` stand alone.

## Rules the database enforces

- **Links stay inside an organization.** Foreign keys between tenant tables are composite:
  `(tenant_id, company_id)` references `companies (tenant_id, id)`. An owner must be a member:
  `(tenant_id, owner_id)` references `tenant_memberships (tenant_id, user_id)`.
- **Rows of other organizations are invisible.** See [multi-tenancy.md](multi-tenancy.md).
- **History is append-only.** The API's account may insert into `audit_logs` but not update or delete.
- **One default pipeline** per organization, **unique tag and team names**, and **one execution per workflow and event**,
  each through a unique index.

## Conventions

- **Archiving.** Leads, contacts, companies, deals, tasks, activities, notes and workflows are marked with `deleted_at`
  and hidden by a query filter. Foreign keys restrict deletion, so nothing disappears by cascade within CRM data.
- **Concurrent edits.** PostgreSQL's `xmin` serves as version number. An update with an old version gets a 409 response.
- **Search.** A generated `search_text` column with a trigram index makes "contains" searches fast.
- **Enums** are stored as text, readable in SQL and safe to reorder in code.
- **Board order.** `board_position` is a decimal between its neighbours, so moving a card updates one row.

## Indexes

Every index on tenant data starts with `tenant_id`, followed by what lists filter and sort by, for example
`leads (tenant_id, owner_id, status)`. Partial indexes cover the queues: unsent email, unprocessed events, open tasks
with a due date and unread notifications.

## Growth

`audit_logs`, `activities` and `notifications` grow fastest. If they become a burden, partition `audit_logs` by month
first. It has no foreign keys pointing at it.
