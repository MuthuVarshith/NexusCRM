# NexusCRM

A multi-tenant CRM for sales teams: leads, contacts, companies, deals on a drag-and-drop board, activities, tasks,
reports, live notifications and simple workflow automation. Many organizations share one installation and never see each
other's data, which the application and PostgreSQL enforce independently.

## Live demo

**[Open NexusCRM](https://nexuscrm-za3q.onrender.com)** and sign in with a [demo login](#demo-login). It runs on a free server that sleeps when nobody
uses it, so the first visit can take a minute.

## Demo video

**[▶ Watch the demo video](https://cdn.jsdelivr.net/gh/MuthuVarshith/NexusCRM@main/docs/screenshots/demo.mp4)** (40 seconds, plays in the browser)

[![A walkthrough: signing in, creating and converting a lead, winning the deal on the board, reports and dark mode](docs/screenshots/demo.gif)](https://cdn.jsdelivr.net/gh/MuthuVarshith/NexusCRM@main/docs/screenshots/demo.mp4)

It shows the real application with its demo data: signing in, creating a lead, converting it, winning the deal on the
board, reports and dark mode.

## Demo login

The demo organization, Larkspur Supply, has an account for every role. They all use the password `demo-password-2026`.

| Email | Role | What to look at |
| --- | --- | --- |
| `maya@larkspur.example` | Owner | Everything. Start here |
| `tomas@larkspur.example` | Admin | Team management, automation, settings |
| `priya@larkspur.example` | Sales manager | The whole team's pipeline and reports |
| `daniel@larkspur.example` | Sales representative | A representative's daily work |
| `aiko@larkspur.example` | Sales representative | The same role, with other records |
| `leila@larkspur.example` | Sales representative | The same role, with other records |
| `owen@larkspur.example` | Support agent | Customers and tasks, without deals |

These accounts hold invented data. They work in the [live demo](#live-demo), and in your own copy once you have added the
demo data, as described [below](#try-it-with-docker). Everybody shares them, so please leave the data tidy.

## Screenshots

![Overview](docs/screenshots/overview.png)

| Sales pipeline | Deal |
| --- | --- |
| ![Sales pipeline](docs/screenshots/pipeline.png) | ![Deal](docs/screenshots/deal.png) |
| **Leads** | **Reports, dark mode** |
| ![Leads](docs/screenshots/leads.png) | ![Reports](docs/screenshots/reports-dark.png) |

## What it does

- **Organizations and people.** Registration, email confirmation, invitations, teams, five roles with adjustable
  permissions, and one account that can belong to several organizations.
- **Sales.** Leads with scoring, duplicate warnings, CSV import and conversion; contacts with tags; companies; deals in
  several currencies; any number of pipelines.
- **Daily work.** One timeline per record, tasks with reminders, notifications that arrive without reloading, search.
- **Insight.** A dashboard and eight reports with CSV export, and an audit log of every change.
- **Automation.** "When a lead is created, if the source is not an import, assign it and create a task."

## Technology

| Part | Built with |
| --- | --- |
| API | C# 15, ASP.NET Core 11, EF Core 11, Identity, FluentValidation, SignalR, Quartz.NET, Serilog, OpenTelemetry |
| Web | Angular 22 (standalone components, signals), Angular Material and CDK, SCSS, RxJS |
| Data | PostgreSQL 19, Redis 8 |
| Tests | xUnit v3, NSubstitute, Testcontainers, Vitest, Playwright, axe |
| Delivery | Docker, Docker Compose, GitHub Actions |

The backend is a modular monolith in four layers. [docs/architecture.md](docs/architecture.md) explains the layers and
the main decisions.

```
backend/
  NexusCRM.Domain           Entities and business rules
  NexusCRM.Application      Use cases, validation, permissions
  NexusCRM.Infrastructure   Database, email, background jobs
  NexusCRM.API              HTTP, cookies, SignalR
  NexusCRM.Tests            Unit and integration tests
frontend/nexus-crm-ui/      Angular application, unit tests in src/, browser tests in e2e/
docker/                     Database initialization, single image for free hosting
docs/                       Design documents
```

## Try it with Docker

You need Docker with Compose v2.24 or newer.

```bash
cp .env.example .env        # then replace the three passwords
docker compose --profile app up -d --build
```

Open <http://localhost:8080> and create an organization. Emails arrive in the bundled inbox at <http://localhost:8025>.

To look around with data instead, add the demo organization and use a [demo login](#demo-login):

```bash
docker compose --profile app run --rm -e ASPNETCORE_ENVIRONMENT=Development api seed-demo
```

## Put a demo online for free

[![Deploy to Render](https://render.com/images/deploy-to-render-button.svg)](https://render.com/deploy?repo=https://github.com/MuthuVarshith/NexusCRM)

The button creates the application and a PostgreSQL 19 database on [Render](https://render.com)'s free plan.
[docs/deployment.md](docs/deployment.md#free-hosting) has the steps and the limits.

## Develop

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download), Node.js 24 and Docker.

```bash
cp .env.example .env
docker compose up -d postgres redis mailpit
```

**Backend**, at <http://localhost:5080>, with its API reference at <http://localhost:5080/scalar>:

```bash
cd backend
dotnet run --project NexusCRM.API -- migrate      # create or update the database
dotnet run --project NexusCRM.API -- seed-demo    # optional demo data
dotnet run --project NexusCRM.API
```

The development settings contain the placeholder passwords from `.env.example`. If you changed them, set
`ConnectionStrings__Database`, `ConnectionStrings__Migrations` and `ConnectionStrings__Redis` as environment variables
or with `dotnet user-secrets`.

**Frontend**, at <http://localhost:4200>, forwarding `/api` and `/hubs` to the backend:

```bash
cd frontend/nexus-crm-ui
npm ci
npm start
```

After changing the API, run `npm run api:types` with the backend running to renew the TypeScript types.

### Migrations

```bash
cd backend
dotnet tool install --global dotnet-ef --version 11.0.1
dotnet ef migrations add <Name> --project NexusCRM.Infrastructure --startup-project NexusCRM.API --output-dir Persistence/Migrations
dotnet run --project NexusCRM.API -- migrate
```

A new table that belongs to an organization also needs a row-level security policy; see
[docs/multi-tenancy.md](docs/multi-tenancy.md#adding-a-table). A test fails if it is missing.

## Test

```bash
cd backend && dotnet test                                        # needs Docker for the integration tests

cd frontend/nexus-crm-ui
npm test                                                         # components, forms, guards, services
npm run lint && npm run typecheck
npx playwright install chromium && npm run e2e                   # needs the Docker stack on port 8080
```

[docs/testing-strategy.md](docs/testing-strategy.md) says what is tested where.

## Configuration

Compose reads `.env`. The API itself reads the standard ASP.NET Core configuration, so every setting can be an
environment variable:

| `.env` | API setting | Meaning |
| --- | --- | --- |
| `POSTGRES_*` | `ConnectionStrings__Migrations` | Owner account, used only to migrate |
| `APP_DB_PASSWORD` | `ConnectionStrings__Database` | The API's own account, which cannot bypass tenant isolation |
| `REDIS_PASSWORD` | `ConnectionStrings__Redis` | Cache and live messages; may be left out with a single API instance |
| `PUBLIC_URL` | `App__PublicUrl` | Address in the browser, used in email links |
| `REQUIRE_SECURE_COOKIES` | `Security__RequireSecureCookies` | Must be `true` behind HTTPS |
| `EMAIL_*` | `Email__*` | SMTP server |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | same name | Optional collector for traces and metrics |

[docs/deployment.md](docs/deployment.md) covers production.

## Documentation

- [Architecture](docs/architecture.md)
- [Database design](docs/database-design.md)
- [API design](docs/api-design.md)
- [Authentication and authorization](docs/authentication-and-authorization.md)
- [Multi-tenancy](docs/multi-tenancy.md)
- [Security](docs/security.md)
- [Testing strategy](docs/testing-strategy.md)
- [Deployment](docs/deployment.md)
- [Development roadmap](docs/development-roadmap.md)
