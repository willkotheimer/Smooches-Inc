# 7 — Post-Deploy Data Tasks

[← 6 Auth](6-Auth-Entra.md) · [Index](README.md)

## Schema changes (no ORM migrations)
This app applies SQL by hand, not via EF migrations. When the schema changes:
- Edit [`Smooches.UI/sql/01-create-database.sql`](../Smooches.UI/sql/01-create-database.sql) and keep it
  **idempotent** (guard with `IF NOT EXISTS`) with sensible defaults so existing rows stay valid.
- **Apply to every environment** (local + Azure) **before** the code that reads the new column deploys.
  Nothing in the pipeline runs these automatically — you apply them ([3](3-SQL-Database.md)).

## Identity relink (built in phase 1)
Existing rows key users by their old Firebase `uid`. The API relinks automatically on each user's
**first Entra sign-in** (`POST /api/me/provision`, see `SmoochesApp/Services/UserProvisioningService.cs`):
- The new key is the token's **object id** (`oid`). `Users.Uid` and every reference to it (services,
  orders as assignee and as requester, reviews, partner links) are rewritten to it in one transaction.
  The old uid is kept in `Users.LegacyFirebaseUid`.
- The match is by the **verified `email` claim in the access token**, never by anything the client sends.
- It's idempotent: an account already keyed by its oid is just returned.
- It refuses to guess: if two old users share an email, it creates a fresh account and logs a warning.

Note: the relink rewrites every reference, not just the user row. `uid` is the cross-entity join key,
which is why `02-entra-relink.sql` makes `FK_Services_Users` cascade on update.

## Duplicate-record gotcha
A database copied between environments can carry **duplicate users for the same email** (one with data,
one empty). Run the pre-flight query at the top of `02-entra-relink.sql` first. If it returns rows,
delete or re-email the empty duplicate **before** that person signs in, then re-check with a
`SELECT ... WHERE Email = '<email>'`.

## Verify
- The signed-in user sees their own data.
- No empty/duplicate row is linked to the live identity.

## Notes
- **Version-control the schema script** (idempotent DDL) — it's reviewable and repeatable.
- **Don't commit real seed/DB dumps** to this repo. The anonymized `seed-data.demo.json` is fine; real
  exports stay gitignored.
