# Authentication and authorization

## Sessions, not tokens

The browser holds an encrypted, HttpOnly cookie with a user id and a session id. Everything else is in the
`user_sessions` table: active organization, expiry and revocation. Scripts cannot read the cookie, and signing out,
changing a password, deactivating a member or changing a role takes effect on the next request. JWTs in browser storage
offer neither. The price is one indexed query per request.

| | |
| --- | --- |
| Cookie | `__Host-nexus-session`, HttpOnly, Secure, SameSite=Lax (no prefix when secure cookies are off) |
| Lifetime | 12 hours after the last use, or 14 days with "Keep me signed in" |
| Request forgery | Antiforgery token in `X-XSRF-TOKEN` for every write; the SignalR hub checks the `Origin` header |
| Passwords | At least 10 characters with 5 different ones; hashed by ASP.NET Core Identity (PBKDF2) |
| Failed sign-ins | Locked for 15 minutes after 5; 20 attempts per minute and address on all sign-in endpoints |

Encryption keys for cookies are stored in PostgreSQL, so API instances share them and restarts do not sign people out.

## Account flows

- **Registration** creates the user, the organization, its default pipeline and starter workflows in one transaction.
- **Email confirmation** is not needed to look around, but it is needed to invite people.
- **Password reset** links work once, and a reset ends every session.
- **Invitations** are random tokens, stored as hashes and valid for seven days. An address that already has an account must
  be signed in to accept, so a forwarded link cannot be used by someone else.

Sign-in and password reset answer the same for known and unknown addresses.

## Roles

| | Owner | Admin | Sales manager | Sales representative | Support agent |
| --- | :-: | :-: | :-: | :-: | :-: |
| Leads and deals | all | all | all | own | none |
| Archive, assign and import | yes | yes | yes | | |
| Contacts and companies | yes | yes | yes | create and edit | edit |
| Tasks | all | all | all | own | own |
| Reports and exports | yes | yes | yes | | |
| Pipelines, workflows, teams | yes | yes | yes | | |
| Members, settings, audit log | yes | yes | | | |

Organizations can change what each role includes, except the Owner's. Nobody can manage a member above them or grant a
role above their own. An organization always keeps at least one active owner.

## Where it is checked

1. **Endpoints** are closed by default. `[HasPermission(...)]` names what an action needs.
2. **Records.** Services start every query from `RecordAccess`, which narrows leads and deals to the member's own when
   the role says so. A hidden record answers 404.
3. **Actions** that depend on content, such as giving a lead to someone else, are checked in the service.
4. **The interface** hides what a role cannot use. This is not a security boundary.

## Adding a permission

Add it to the `Permission` enum and the role defaults in `Domain/Identity/Permissions.cs`, use it on the endpoint, renew
the TypeScript types, and give it a label in `features/team/roles.ts`. A frontend test fails until the label exists.
