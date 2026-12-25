# Architecture

NexusCRM is a modular monolith: one API process and one database, split into modules by folder and into layers by
project. Its load and team size do not justify separate services. The parts that could be separated later, such as
automation and email, already communicate through tables instead of direct calls.

```mermaid
flowchart LR
  Browser["Angular app"] -->|"HTTPS, cookies"| Nginx
  Nginx -->|"/api, /hubs"| API["ASP.NET Core API"]
  Nginx --> Files["Static files"]
  API --> PG[("PostgreSQL")]
  API --> Redis[("Redis")]
  API --> SMTP
  subgraph API process
    API
    Jobs["Quartz jobs"]
  end
  Jobs --> PG
```

## Layers

| Project | Knows about | Contains |
| --- | --- | --- |
| `Domain` | nothing else | Entities, state changes and rules, such as "a lost deal needs a reason", roles and default permissions |
| `Application` | Domain | One service per module, validators, permission checks, queries, the workflow engine |
| `Infrastructure` | Application | EF Core configuration, migrations, interceptors, email, jobs, demo data |
| `API` | all | Controllers, cookies, middleware, SignalR hub, error responses |

Controllers bind a request, call one service method and return its result. A request passes through forwarded headers,
logging, authentication, rate limiting, `SessionMiddleware` (user, organization and permissions into `WorkContext`),
`RequestForgeryMiddleware`, authorization, validation and then the controller.

## Decisions

**No repository layer.** Services query `IAppDbContext` directly. EF Core already is a unit of work with repositories, and
wrapping it would hide projections, paging and concurrency. What must not be forgotten, visibility, sits in one class
(`RecordAccess`) that every query starts from.

**Two deliberate impurities.** `User` extends ASP.NET Identity's `IdentityUser`, so Domain references the small Identity
stores package. Application references the Npgsql provider for case-insensitive search. Avoiding either would need
mapping code or abstractions with a single implementation.

**Events through an outbox.** When a service changes a lead, deal or task, it stores an event in the same transaction.
A job picks events up every two seconds and runs matching workflows. Nothing is lost when the process stops, and a slow
workflow never delays the person who triggered it.

**Workflows run once.** Each event creates at most one execution per workflow (a unique index guarantees it), and an
execution commits together with everything it changed. Failed executions are retried up to five times. Workflows can
trigger others only three levels deep, so two rules cannot chase each other forever.

**Jobs keep no state in Quartz.** Quartz only says when to look. Work is claimed in PostgreSQL with
`FOR UPDATE SKIP LOCKED`, so every API instance can run the jobs without coordination.

**Notifications are rows first.** They are saved with the change that caused them and pushed over SignalR after the
commit. A browser that was offline finds them through the REST API.

**Redis holds nothing important.** It carries SignalR messages between API instances and caches dashboard numbers for 30
seconds. When it is down, numbers are computed each time and the API reports itself as degraded.

**Money.** A deal keeps its value, its currency and the exchange rate used, and stores the result in the organization's
currency. Totals therefore do not move when rates change. Rates are typed in; there is no rate service.

**Time.** Everything is stored in UTC. Report periods and "today" follow the organization's time zone.

## Frontend

Standalone components with signals; no NgModules and no state library.

- `core/` holds the API clients, session, guards, interceptor and page frame. Types come from the API's OpenAPI document,
  so a renamed field is a compile error.
- `shared/` holds everything used by more than one feature: fields, dialogs, charts, timeline, lists.
- `features/` holds one folder per screen area, loaded when first visited.

Lists keep search, filters, sorting and page in the address bar, so views can be shared and the back button works.
`load()` and `<app-resource>` give every screen the same loading, error and empty states. Changing organization reloads
the page, so nothing of the previous organization can stay in memory. The charts are small SVG and CSS components,
because the four forms needed do not justify a chart library.

Hiding a button is a courtesy. The API checks every permission again.
