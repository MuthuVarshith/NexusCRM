# Security

## Measures

| Risk | Answer |
| --- | --- |
| Access to another organization | Four layers, see [multi-tenancy.md](multi-tenancy.md) |
| Guessing record ids | Every query starts from what the member may see; anything else is a 404 |
| Stolen session through scripts | HttpOnly cookies; a Content Security Policy that only allows the site's own scripts; Angular's escaping |
| Cross-site requests | Antiforgery token, SameSite cookies, `Origin` check on the hub, no CORS origins by default |
| Password guessing | Lockout, rate limit per address, same answer for unknown accounts |
| SQL injection | EF Core and parameters; sort fields come from a fixed list |
| Dangerous uploads | Only CSV up to 5 MB and 5,000 rows, checked by content, read in memory and never stored |
| Formulas in exported CSV | Cells that a spreadsheet would run are neutralized |
| Overposting | Requests have their own types; owner, organization and status cannot be slipped in |
| Leaking internals | Unexpected errors return a general message and a correlation id; details stay in the log |
| Open redirects | After signing in, only paths inside the app are followed |
| Covering tracks | An audit row per change, written in the same transaction, which the API's account cannot edit |
| Container escape | Images run without root, with a read-only file system and no capabilities |
| Vulnerable packages | CI fails on known vulnerabilities |

The audit log names changed fields with old and new values. Password hashes, tokens and other secrets are never included.

## Secrets

`.env` is ignored by Git and `.env.example` has placeholders only. `appsettings.Development.json` repeats those
placeholders so that a fresh checkout runs; they are not credentials of any real system. In production, provide secrets
through the platform's secret store as environment variables.

## Known limitations

- **No second factor and no single sign-on.** Identity supports both; neither has a user interface yet.
- **Registration tells whether an address has an account.** Hiding it would need registration to continue by email.
  Rate limiting slows down probing.
- **Rate limits count per API instance.** With several instances the effective limit is higher.
- **`style-src 'unsafe-inline'`** is needed by Angular's component styles and Material. Scripts have no such exception.
- **No encryption per organization.** Data at rest relies on disk or database encryption by the host.
- **No self-service deletion.** Archiving hides records. Erasing a person or an organization completely, as GDPR may
  require, is a manual database task.
- **Audit entries are kept forever.** There is no retention setting.
- **No external penetration test** has been done.
