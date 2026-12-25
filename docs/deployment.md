# Deployment

## Images

| Image | From | Runs |
| --- | --- | --- |
| API | `backend/Dockerfile` | The API on port 8080. With the argument `migrate`, it updates the database and exits. |
| Web | `frontend/nexus-crm-ui/Dockerfile` | nginx on port 8080 with the built Angular app. It forwards `/api` and `/hubs` to `API_UPSTREAM`. |

Both run without root and work with a read-only file system.

## Environments

| | Development | Test (CI) | Production |
| --- | --- | --- | --- |
| Settings | `appsettings.Development.json` | set by the test fixture | environment variables |
| Database | Compose | one Testcontainers instance per run | managed or Compose |
| Email | Mailpit | captured | SMTP |
| API reference | yes | no | no |
| Logs | readable | readable | JSON lines |

## Going live with Compose

1. Copy `.env.example` to `.env`. Set long random passwords and your SMTP server.
2. Set `PUBLIC_URL` to the public `https://` address and `REQUIRE_SECURE_COOKIES=true`.
3. Put a TLS proxy (Caddy, Traefik or a cloud load balancer) in front of the web container. It must set
   `X-Forwarded-Proto: https`.
4. So that rate limits and the audit log see real client addresses, tell nginx which proxy to trust by adding
   `set_real_ip_from <proxy network>;` and `real_ip_header X-Forwarded-For;` to `nginx/default.conf.template`.
5. Start with `docker compose --profile app up -d --build`.

Mailpit is part of the Compose file for local use. Its port is bound to localhost; remove the service when you use a real
mail server.

On Kubernetes or a similar platform, run `migrate` as a job before the rollout and give the owner connection string only
to that job.

## Migrations

`migrate` applies pending migrations and renews the grants of the API's account. The API never migrates by itself, so
several instances cannot race and it needs no rights to change tables.

Old and new versions overlap during a rollout. Make changes in steps: add a column, deploy code that uses it, and remove
the old one in a later release.

There is no automatic rollback. Correct a bad migration with a new one, or restore a backup.

## Health

- `/health/live` says the process runs. Restart when it fails.
- `/health/ready` checks the database and Redis. Stop sending traffic when it fails; restarting does not help. Without
  Redis it reports `Degraded` and still answers 200.
- `/healthz` on the web container covers nginx only.

## Backups

Everything of value is in PostgreSQL, including the keys that encrypt cookies. Use the provider's point-in-time recovery
or, at the least, a nightly dump kept elsewhere, and practise restoring it:

```bash
docker compose exec -T postgres pg_dump -U nexuscrm_owner -Fc nexuscrm > nexuscrm.dump
docker compose exec -T postgres pg_restore -U nexuscrm_owner -d nexuscrm --clean --if-exists < nexuscrm.dump
```

Redis needs no backup.

## Monitoring

Logs go to standard output as JSON with user, organization and correlation id. Set `OTEL_EXPORTER_OTLP_ENDPOINT` to send
traces and metrics to an OpenTelemetry collector. Useful alerts: readiness failing, the rate of 5xx responses, rows in
`outbox_events` unprocessed for more than a few minutes, and `email_messages` with several attempts.

## Scaling

Add API instances behind the proxy; sessions, keys and jobs are shared through PostgreSQL and live messages through Redis.
SignalR needs sticky sessions when a client falls back from WebSockets. Read
[the note about PgBouncer](multi-tenancy.md#row-level-security) before adding a connection pooler.
