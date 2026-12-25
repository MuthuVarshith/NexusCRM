# API design

REST over JSON under `/api/v1`. In development the full reference is at `/scalar`, generated from the code, and the
OpenAPI document at `/openapi/v1.json`. Neither is served in production.

## Conventions

- Plural nouns, standard verbs. A state change that has rules is its own resource: `PUT /deals/{id}/stage`,
  `PUT /leads/{id}/status`, `POST /leads/{id}/convert`.
- The organization never appears in a URL or body. It comes from the session.
- JSON is camelCase, enums are names, numbers are numbers, and times are ISO 8601 in UTC.
- `DELETE` archives CRM records and answers 204.

**Lists** take `page`, `pageSize` (at most 100), `search`, `sort` (`name`, or `-createdAt` for descending) and filters
such as `status` or `ownerId`, and return:

```json
{ "items": [], "page": 1, "pageSize": 25, "totalCount": 90 }
```

**Updates** send back the `version` they were read with. If someone else saved in between, the answer is 409 with the
code `stale`.

## Errors

Errors follow RFC 9457 (`application/problem+json`). The `title` is written for users, and `correlationId` finds the
request in the log.

```json
{
  "title": "Check the highlighted fields.",
  "status": 400,
  "errors": { "email": ["Enter a valid email address."] },
  "correlationId": "9880e3741e86676ee9c395357d2469a0"
}
```

| Status | Meaning | `code` |
| --- | --- | --- |
| 400 | Invalid fields, or a missing antiforgery token | `antiforgery` |
| 401 | Not signed in, or wrong credentials | |
| 403 | The role does not include this | |
| 404 | Does not exist, is in another organization, or is not visible to this person | |
| 409 | Changed meanwhile, looks like a duplicate, or a linked record is gone | `stale`, `duplicate`, `missing-link` |
| 422 | A business rule forbids it, such as losing a deal without a reason | |
| 429 | Too many requests | |

A 404 never says which of its three reasons applies.

## Endpoints

| Area | Paths |
| --- | --- |
| Session and account | `/auth/session`, `/auth/register`, `/auth/login`, `/auth/logout`, `/auth/forgot-password`, `/auth/reset-password`, `/auth/verify-email`, `/auth/profile`, `/auth/password`, `/auth/sessions`, `/auth/switch-organization`, `/auth/invitations` |
| Organization | `/organizations`, `/organizations/current`, `/organizations/current/roles`, `/members`, `/members/invitations`, `/teams` |
| Leads | `/leads`, `/{id}/status`, `/{id}/owner`, `/{id}/convert`, `/{id}/history`, `/bulk`, `/duplicates`, `/import`, `/export` |
| Customers | `/contacts`, `/contacts/tags`, `/companies`, each with `/history` and `/export` |
| Deals | `/deals`, `/{id}/stage`, `/{id}/outcome`, `/{id}/owner`, `/{id}/stages`, `/pipelines`, `/pipelines/{id}/board` |
| Work | `/activities`, `/notes`, `/tasks`, `/tasks/{id}/completed`, `/notifications` |
| Insight | `/dashboard`, `/reports/{kind}`, `/reports/{kind}/export`, `/audit-logs`, `/search` |
| Automation | `/workflows`, `/workflows/triggers`, `/{id}/active`, `/{id}/executions` |

Live notifications use SignalR at `/hubs/notifications`. The server sends `NotificationReceived` with the same shape as
`GET /notifications`; clients send nothing.

## Calling it from a script

`GET /auth/session` sets the `XSRF-TOKEN` cookie. Send its value as `X-XSRF-TOKEN` with every write. Fetch it again after
signing in, because the token belongs to the signed-in user.

## Versions

A breaking change gets a new `/api/v2` route next to the old one. Adding fields is not a breaking change.
