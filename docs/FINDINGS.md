# Findings Register

**Append-only.** Governed by [PLAN.md §1](PLAN.md#1-how-this-plan-is-governed). This is the durable log
of defects, risks, surprises and rule breaches.

Each entry records:
- an ID and the date found;
- the root cause and severity;
- its **resolution**: `Fixed`, `Mitigated`, or `Pending`, with the plan step that will close it;
- the **residual risk** ("none" only if proven);
- the **closing test**: the test that keeps it from coming back, where one is possible.

To change an entry's resolution, append a dated **Update** line beneath it; never rewrite the
original text. To withdraw a finding, append a new finding that says so.

F-0001 to F-0004 were recorded retroactively on 2026-12-12, from work on PR #92.

---

## F-0001 — The relink failed on real SQL Server because of `FK_Services_Users`

- **Found:** 2026-12-06. **Severity:** High: every existing user's first sign-in would have failed.
- **Root cause:** `FK_Services_Users` was `NO ACTION`. Changing `Users.Uid` broke the foreign key
  whichever table was updated first. The in-memory test database doesn't enforce foreign keys, so
  the unit tests passed. Running the opt-in test against a scratch SQL Server database showed
  "The UPDATE statement conflicted with the REFERENCE constraint".
- **Resolution:** Fixed in commit `b7b8ec8` by ADR-0009: `ON UPDATE CASCADE`, Users updated first,
  in one transaction.
- **Residual risk:** the closing test only runs when `SMOOCHES_SQL_TEST_CONNECTION` is set, so CI
  doesn't run it. A future foreign key onto `Users.Uid` without `ON UPDATE CASCADE` would bring the
  bug back unnoticed. Stage 4 adds `Partnerships`, which has no foreign key onto `Users`.
- **Closing test:** `SmoochesApp.Tests/Services/UserProvisioningSqlServerTests.cs`,
  `Relink_succeeds_on_sql_server_with_the_services_foreign_key`.

## F-0002 — NuGet vulnerability warning for `System.Security.Cryptography.Pkcs`

- **Found:** 2026-12-06. **Severity:** Low (a build warning; existed before phase 1).
- **Root cause:** NU1902/NU1903 on a package that the SQL Server driver brings in transitively.
- **Resolution:** Pending. Not on the plan yet; needs a decision on pinning a patched version.
- **Residual risk:** whatever the advisory describes, until it's patched.
- **Closing test:** none possible; the build warning itself is the check.

## F-0003 — Netlify deploy previews fail on every PR

- **Found:** 2026-12-06. **Severity:** Low (the PR shows a red check that means nothing).
- **Root cause:** the old Netlify site is still connected to the repo, and its config cancels builds.
  It failed on PRs #90 and #91 too.
- **Resolution:** Pending: plan step 2.10 retires Netlify.
- **Residual risk:** a real failing check could be dismissed as "just Netlify".
- **Closing test:** none; closed by removing the integration.

## F-0004 — The local `Smooches.UI/.env` still holds the old Firebase values

- **Found:** 2026-12-06. **Severity:** Low. The file is git-ignored, so nothing leaked.
- **Root cause:** phase 1 removed Firebase from the code, but `.env` is the operator's local file.
- **Resolution:** Pending: plan step 1.6.
- **Residual risk:** none to the app; the values are unused.
- **Closing test:** none.

## F-0005 — Merging PR #92 deploys, and the deploy fails without the Azure setup

- **Found:** 2026-12-12. **Severity:** Medium (a failed production deploy, and confusion about why).
- **Root cause:** [deploy.yml](../.github/workflows/deploy.yml) runs its provision and deploy jobs on
  every push to `main`. They need `smooches-rg`, the deploy service principal, and the GitHub
  secrets and variables, none of which exist yet.
- **Resolution:** Pending: PLAN stage 2 does steps 2.2–2.4 before the merge in 2.5.
- **Residual risk:** someone merging early. The plan says not to.
- **Closing test:** none; it's an ordering rule.

## F-0006 — The Bicep's serverless database would cost more than expected and load slowly

- **Found:** 2026-12-12. **Severity:** Medium (cost).
- **Root cause:** [infra/main.bicep](../infra/main.bicep) uses General Purpose serverless with a
  60-minute auto-pause. Billing is per second awake, at least 0.5 vCore, so normal use by one couple
  could cost about $25–30/month, against $4.90 for Basic. Waking from pause takes up to a minute.
- **Resolution:** Pending: ADR-0013 (proposed) and plan step 2.1.
- **Residual risk:** the estimate depends on use; actual cost is only known after deploying.
- **Closing test:** none; check the Azure bill a month after deploying.

## F-0007 — WebSockets aren't turned on for the API in the Bicep

- **Found:** 2026-12-12. **Severity:** Low (SignalR would fall back to slower long polling).
- **Root cause:** the API's `siteConfig` in [infra/main.bicep](../infra/main.bicep) doesn't set
  `webSocketsEnabled`.
- **Resolution:** Pending: plan step 3.3.
- **Update 2026-12-12:** ADR-0016 reordered the stages; this is now plan step **4.4**.
- **Residual risk:** none once set.
- **Closing test:** stage 3 production check: the browser's network tab shows a WebSocket connection
  to `/hubs/notifications`.

## F-0008 — The deploy workflow's Bicep parameters are run together on one line

- **Found:** 2026-12-12. **Severity:** Low (works today).
- **Root cause:** in [deploy.yml](../.github/workflows/deploy.yml), `sqlAdminPassword`,
  `entraAuthority` and `entraAudience` share one line instead of one per line. The shell still splits
  them correctly. But a SQL password containing a single quote would break the command, because
  each value is wrapped in single quotes.
- **Resolution:** Pending. Fix with step 2.1 (it's a CI change, so it needs the operator's OK), and
  generate the SQL password without quotes in step 2.4.
- **Residual risk:** none after the fix.
- **Closing test:** the provision job succeeding on the first deploy.
