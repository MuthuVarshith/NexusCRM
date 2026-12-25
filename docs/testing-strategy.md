# Testing strategy

Tests sit at the level where the risk is. Rules are tested as plain code. Everything about tenants, permissions,
transactions and SQL is tested against a real PostgreSQL, because an in-memory substitute has no row-level security, no
constraints and no `SKIP LOCKED`.

| Level | Tools | Covers |
| --- | --- | --- |
| Backend unit | xUnit, NSubstitute | Domain rules, role defaults, validators, workflow conditions, CSV, time zones |
| Backend integration | WebApplicationFactory, Testcontainers | The API over HTTP with a real database: accounts, CRUD, isolation, roles, conversion, automation, reports, live notifications |
| Frontend unit | Vitest, Angular TestBed | Guards, session, interceptor, form validation, error mapping, board moves, list state, components |
| End to end | Playwright, axe | The whole stack in a browser |

## Tenant isolation

`TenantIsolationTests` tests each layer alone, with the ones above it switched off: requests to every read and write
endpoint with foreign ids, the write guard, raw SQL as the API's database account, foreign keys, and connections
returning to the pool. Two tests look at the whole schema, so new tables are covered without anybody remembering.

The integration tests connect as `nexuscrm_app`, like production. As the table owner they would prove less.

## End to end

- `sales-flow.spec.ts` registers an organization, signs in, creates and converts a lead, creates a deal, drags it, wins
  another, completes a task and checks the dashboard. It fails on any error in the browser console, which includes
  violations of the Content Security Policy.
- `tenancy-and-roles.spec.ts` checks isolation from the outside, and follows an invitation from email to the first
  automatically assigned lead.
- `accessibility.spec.ts` checks the main screens against WCAG 2.1 A and AA rules in light and dark mode. Automatic
  checks find only part of the problems and do not replace a test with a screen reader.

Every test creates its own organization, so they run in parallel and can be repeated on the same database. The limit of 20
sign-in requests per minute applies to them too; running the suite several times within a minute can hit it.

## Running

```bash
cd backend
dotnet test                                                     # everything, about half a minute
dotnet test --filter-class "*TenantIsolationTests"              # one class
dotnet test --coverage --coverage-output-format cobertura       # with coverage

cd frontend/nexus-crm-ui
npm test                                                        # or npm run test:watch, npm run test:coverage
npm run e2e                                                     # against http://localhost:8080
E2E_BASE_URL=http://localhost:4200 npm run e2e                  # against the development servers
```

`E2E_BROWSER=/usr/bin/google-chrome` uses an installed browser instead of Playwright's download.

## Not covered

There are no load tests and no visual comparison of screenshots. Only Chromium is used, not Firefox or Safari.
