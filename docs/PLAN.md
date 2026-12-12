# Smooches — Delivery Plan

**If you are a new session (human or Claude), read this first.** It says what is being built, in
what order, what is already done, and who does each step. The design for each feature is in
[NotificationsPlan/](../NotificationsPlan/README.md); this file is the order of work and its status.

- **Created:** 2026-12-12. **Last status update:** 2026-12-12.
- **Decision log:** [decisions/ADR.md](decisions/ADR.md) (append-only). Next ID: **ADR-0023**.
- **Findings:** [FINDINGS.md](FINDINGS.md) (append-only). Next ID: **F-0009**.

---

## 1. How this plan is governed

Adapted from Household (Viziwork) and BusinessAnalytics. It isn't retroactive: work done before
2026-12-12 is recorded, not redone.

1. **The plan is binding.** Work proceeds in the order below. Steps aren't skipped, reordered,
   added or dropped without a justification.
2. **Every change to the plan needs a decision entry first.** Append an ADR to
   [decisions/ADR.md](decisions/ADR.md) that says what changes, why, and the options considered,
   then edit this file and cite the ADR next to the change. The ADR is written **before** the plan
   edit and before any code it authorizes.
3. **Status updates aren't decisions.** Ticking a step done needs no ADR, but it must cite its
   evidence: a commit, PR, test run or command output.
4. **The logs are append-only.** Never edit, reorder or delete an ADR or finding. To reverse one,
   append a new entry that names the old ID and says it's superseded. IDs are never reused.
5. **Three options for architectural choices.** An ADR for an architectural decision lists at
   least three candidates, each with how it works, its advantages and its risks, and marks one
   `[RECOMMENDED]`. Two are enough if the ADR explains why no third is viable.
6. **Problems go in [FINDINGS.md](FINDINGS.md), not just chat.** That includes bugs, risks,
   surprises, and any breach of these rules. An unresolved finding says which plan step closes it.
7. **Tests first.** For new behaviour, write the test, see it fail for the intended reason, then
   implement. Include tests that assert what must **not** happen (another couple's data isn't
   visible, a field isn't returned, no text is sent).
8. **Code markers.** Code or SQL that carries out an ADR made from 2026-12-12 on gets a comment
   `Governance-Ref: ADR-XXXX` where the change shows up.
9. **Every new design decision gets a page (ADR-0015).** Before appending the ADR, create a Claude
   Doc titled `Smooches ADR-XXXX: <title>` with the decision, why, the options, what changes in the
   plan, and its provenance. Do this automatically, without asking. Then record its link in the ADR's
   `Page:` line and give the operator the link. "Design" means architecture, schema, API, UI,
   infrastructure or cost, and order of work. Acceptance records, governance-rule changes and findings
   don't get pages. The repo entry wins if the two differ.

### Who does what

| Mark | Meaning |
|---|---|
| 🤖 **Claude** | Claude can do it alone in this repo: code, tests, docs, local builds. |
| 🤖✋ **Claude, with your OK** | Claude can do it, but only after you approve that specific step (see below). |
| 👤 **You** | Needs you: your accounts, payment, a portal Claude can't reach, a phone, or a judgement call. |

**Always ask the operator first** (🤖✋), every time:
- creating or changing anything billable in Azure, or any Azure/Entra identity;
- running SQL against a real database: your local `Smooches` database, or Azure SQL;
- setting GitHub secrets or variables, or changing CI (`.github/workflows/`);
- pushing to GitHub or opening PRs;
- **merging to `main`, which deploys** (merging is always 👤);
- anything in the Entra, Twilio, Apple or Netlify accounts.

Scratch databases Claude creates for testing are fine without asking, as long as they're dropped
afterwards.

---

## 2. Where things stand (2026-12-12)

- **Phase 1 code is done** on branch `phase1-entra-auth`, in
  [PR #92](https://github.com/willkotheimer/Smooches-Inc/pull/92) (open, CI green). It includes
  `azure-deploy-setup` (commit `a32c5a9`), which was never merged separately.
- **Nobody can sign in yet.** The Entra tenant and app registration don't exist.
- **Nothing is deployed.** There is no `smooches-rg`, no Smooches SQL server, and the deploy
  workflow has only ever run its PR checks. The only data is your local `Smooches` database.
- **Tests:** .NET 72 passed, 1 skipped (the opt-in SQL Server test); web 10 passed, typecheck and
  build OK.
- **Current Azure spend:** about $41/month across your other apps (November 2026). Smooches is
  estimated to add about $18/month with a Basic database (ADR-0013, accepted by ADR-0017), plus
  about $5–7/month once Twilio texting starts.

---

## 3. Order of work

Phase 1 → deploy → invite codes → SignalR → order conversations → iOS app, with Twilio during iOS
testing (ADR-0016, which supersedes the ordering in ADR-0012). The iOS app is gated on SignalR working
in production. Texts are an optional mirror of in-app notifications and never gate the App Store
release (ADR-0018). Order conversations sit before iOS provisionally (ADR-0020, Q5).

### Stage 1 — Phase 1: Entra sign-in, tested locally

Design: [NotificationsPlan/1-Entra-Auth.md](../NotificationsPlan/1-Entra-Auth.md). Runbook:
[AzureDeploy/6-Auth-Entra.md](../AzureDeploy/6-Auth-Entra.md).

| ID | Step | Who | Status |
|---|---|---|---|
| 1.1 | Phase 1 code: JWT auth, caller-scoped API, relink by email, React 18 + MSAL, Firebase removed, user picker removed | 🤖 | ✅ Done: PR #92, commits `b7b8ec8` `c0e6098` `ef22531` `58b9936` |
| 1.2 | Create the dedicated External ID tenant (runbook §1) | 👤 | ☐ |
| 1.3 | App registration: SPA redirect `http://localhost:3000`, expose `access_as_user`, grant admin consent, optional `email` claim on the access token, token version 2 (runbook §2) | 👤 (🤖✋ possible once `az` is signed in to the new tenant) | ☐ |
| 1.4 | Email-only user flow `SignUpSignIn-Smooches`, with the Smooches app attached (runbook §3) | 👤 | ☐ |
| 1.5 | Run `sql/02-entra-relink.sql` on your local `Smooches` database; its first result must be empty | 🤖✋ | ☐ |
| 1.6 | Put the tenant values in `appsettings.Development.json` and `Smooches.UI/.env`, and delete the old Firebase lines from `.env` (F-0004) | 🤖 (needs the values from 1.2–1.3) | ☐ |
| 1.7 | Check whether you and your partner are already linked in `UserJoins`; if not, run `sql/manual-link-partners.sql` | 🤖✋ | ☐ |
| 1.8 | Test checklist, runbook §4: sign-in, relink, new user, partner link, isolation, sign-out | 👤 (🤖 does the `curl` 401/200 checks) | ☐ |
| 1.9 | Fix anything 1.8 finds, logging each problem in FINDINGS first | 🤖 | ☐ |

Stage 1 is done when the runbook §4 checklist passes on your machine with real accounts.

### Stage 2 — Deploy to Azure

Runbook: [AzureDeploy/README.md](../AzureDeploy/README.md). **Don't merge PR #92 before 2.2–2.4
are done:** merging deploys, and the deploy fails without them (F-0005).

| ID | Step | Who | Status |
|---|---|---|---|
| 2.1 | Bicep: make the database SKU a parameter, defaulting to Basic (~$4.90/month); send the serverless-only settings only when serverless is chosen. Also put the deploy workflow's Bicep parameters one per line (F-0008; a CI change, so 🤖✋) | 🤖 (ADR-0013, accepted by ADR-0017) | ☐ |
| 2.2 | Create resource group `smooches-rg` and register `Microsoft.Web` and `Microsoft.Sql` | 🤖✋ | ☐ |
| 2.3 | Create the deploy service principal, its GitHub OIDC federated credential, and Contributor on `smooches-rg` | 🤖✋ | ☐ |
| 2.4 | Set the GitHub secrets (`AZURE_*`, `SQL_ADMIN_*`) and variables (`AZURE_RESOURCE_GROUP`, `ENTRA_*`). The SQL password is generated locally and never printed | 🤖✋ | ☐ |
| 2.5 | Merge PR #92 to `main`; the workflow provisions the resources and deploys | 👤 | ☐ |
| 2.6 | Apply `01-create-database.sql`, then `02-entra-relink.sql`, to Azure SQL (needs a temporary firewall rule for your IP) | 🤖✋ | ☐ |
| 2.7 | Copy your local data to Azure SQL ([7-Post-Deploy-Data.md](../AzureDeploy/7-Post-Deploy-Data.md)) | 🤖✋ | ☐ |
| 2.8 | Add the production SPA redirect URI (the Static Web App host) to the Entra app registration | 👤 (🤖✋ possible) | ☐ |
| 2.9 | Verify production ([5-Deploy-and-Verify.md](../AzureDeploy/5-Deploy-and-Verify.md)) and repeat the 1.8 checklist against the live site | 👤 + 🤖 | ☐ |
| 2.10 | Retire Netlify: delete the site or disconnect the repo, and remove the badge and `netlify.toml` (F-0003) | 👤 (account) + 🤖 (repo files) | ☐ |

Stage 2 is done when you both sign in on the production site and see your existing data.

### Stage 3 — Partner invite codes (ADR-0016)

Design: [NotificationsPlan/2-Partner-Invite-Codes.md](../NotificationsPlan/2-Partner-Invite-Codes.md).
It replaces manual linking. The code is shown on screen, not emailed (ADR-0011, accepted by ADR-0017).
One PR.

| ID | Step | Who | Status |
|---|---|---|---|
| 3.1 | `sql/03-partnerships.sql`, which carries over existing confirmed links; add `Partnerships` to the relink | 🤖 | ☐ |
| 3.2 | `PartnershipService` (create, preview, redeem, unlink), rate limiting on redeem, tests first, including the expired, reused, self-redeem and already-partnered cases | 🤖 | ☐ |
| 3.3 | Web: the Link partner page (invite card, have-a-code card, unlink) and the `{ me, partner }` context | 🤖 | ☐ |
| 3.4 | Remove `UserJoins` code and the manual link script (the table is dropped one release later) | 🤖 | ☐ |
| 3.5 | Run `03` on your local database | 🤖✋ | ☐ |
| 3.6 | Test with two fresh accounts | 👤 | ☐ |
| 3.7 | Push and open the PR | 🤖✋ | ☐ |
| 3.8 | Merge (deploys), then apply `03` to Azure SQL | 👤 merge, 🤖✋ SQL | ☐ |

### Stage 4 — Order lifecycle + SignalR (live updates) (ADR-0016)

Design: [NotificationsPlan/3-SignalR-Notifications.md](../NotificationsPlan/3-SignalR-Notifications.md).
The iOS app and Twilio both plug into the notifier this stage creates. One PR.

| ID | Step | Who | Status |
|---|---|---|---|
| 4.1 | `sql/04-order-accepted.sql`; the accept and complete endpoints with their rules; tests first | 🤖 | ☐ |
| 4.2 | `INotifier` + `SignalRNotifier`, the `/hubs/notifications` hub, the access token read from the query string on the hub path only; tests, including that a couple's events never reach a third user | 🤖 | ☐ |
| 4.3 | `PartnerLinked` event when a code is redeemed | 🤖 | ☐ |
| 4.4 | Bicep: `webSocketsEnabled: true` on the API (F-0007) | 🤖 | ☐ |
| 4.5 | Web client: connection, toasts, cache refresh on each event, status chips (Requested → Accepted → Done) | 🤖 | ☐ |
| 4.5a | Notification settings (ADR-0018): **Receive notifications** per user; the notifier reads settings and calls each enabled channel with the message parameters; `smsAvailable` on `GET /api/me` (false until Twilio); the text setting (ADR-0021) hidden while false. Tests for both flag states | 🤖 | ☐ |
| 4.6 | Run `04` on your local database | 🤖✋ | ☐ |
| 4.7 | Two-browser test: order in one window and see it appear in the other without refreshing; accept, then complete; link with a code and see the other screen update | 👤 | ☐ |
| 4.8 | Push the branch and open the PR | 🤖✋ | ☐ |
| 4.9 | Merge (deploys), then apply `04` to Azure SQL and repeat 4.7 in production | 👤 merge, 🤖✋ SQL | ☐ |

### Stage 5 — Order conversations (ADR-0020; placement provisional, Q5)

Design: [NotificationsPlan/6-Order-Conversations.md](../NotificationsPlan/6-Order-Conversations.md).
Messages on an order, in the app; texts point here (ADR-0019). Needs stage 4. One PR.

| ID | Step | Who | Status |
|---|---|---|---|
| 5.1 | Schema script for `OrderMessages`; add `AuthorUid` to the relink | 🤖 | ☐ |
| 5.2 | Messages endpoints and service, tests first: participants only (a third user gets 404), length limits | 🤖 | ☐ |
| 5.3 | `OrderMessagePosted` through the notifier, to the other participant only | 🤖 | ☐ |
| 5.4 | Web: the Messages section on the order view; links from notifications open it | 🤖 | ☐ |
| 5.5 | Run the schema script on your local database | 🤖✋ | ☐ |
| 5.6 | Two-browser test: message about an order and see it arrive live | 👤 | ☐ |
| 5.7 | Push and open the PR | 🤖✋ | ☐ |
| 5.8 | Merge (deploys), then apply the script to Azure SQL | 👤 merge, 🤖✋ SQL | ☐ |

### Stage 6 — iOS app (React Native / Expo), with Twilio during testing (ADR-0016, ADR-0018)

Notes: [NotificationsPlan/5-React-Native-Notes.md](../NotificationsPlan/5-React-Native-Notes.md) and
[4-Twilio-SMS.md](../NotificationsPlan/4-Twilio-SMS.md). This stage gets its own detailed plan, written
as an ADR (with its page) before any code. **Twilio steps (marked 📱) are not required for the App
Store submission** and may move after release without a new ADR (ADR-0018).

| ID | Step | Who | Status |
|---|---|---|---|
| 6.0 | **Gate:** SignalR works in production (4.9 passed). No iOS work starts before this | 👤 confirms | ☐ |
| 6.1 📱 | Open the Twilio account, buy a toll-free number and submit toll-free verification. Started now only because verification takes days; nothing is built for Twilio yet | 👤 | ☐ |
| 6.2 | Write the stage 6 plan and its ADR (structure, auth library, shared event contract) | 🤖 | ☐ |
| 6.3 | Add an Entra redirect URI for the app and for Expo Go | 👤 (🤖✋ possible) | ☐ |
| 6.4 | Expo app: sign-in, menu, order, link partner, order conversations, live updates, notification settings | 🤖 | ☐ |
| 6.5 | Push notifications (Expo) as another notifier channel, following **Receive notifications** | 🤖 | ☐ |
| 6.6 | **Testing phase begins:** test on your phone with Expo Go, then TestFlight | 👤 | ☐ |
| 6.7 📱 | Twilio, built during testing (ADR-0018, ADR-0019): turn on the `Features:Sms` flag path; phone verification and the three-way text setting `SmsMode` (don't text / nudge / full notification, ADR-0021); the text channel with a full template per event and one shared nudge, each ending in the order link; nudges coalesced (one per 30 minutes or until the app is opened); STOP sync; the automatic answer to other replies (rate-limited, reply text never stored). Tests: nobody on "don't text" is ever texted; a nudge never contains a name, service or message; no text carries content that isn't in the app; a message's body is never texted; an inbound reply never changes an order, a conversation or anything but the opt-out (ADR-0022) | 🤖 | ☐ |
| 6.8 📱 | Twilio credentials and the flag as App Service settings, never in the repo | 🤖✋ | ☐ |
| 6.9 📱 | Real-phone test of texts alongside the app: order, accept, message, reply to a text, STOP | 👤 | ☐ |
| 6.10 | Push, PRs, merges | 🤖✋ push, 👤 merge | ☐ |
| 6.11 | App Store Connect listing and submission (Apple account) | 👤 | ☐ |

---

## 4. Not planned

These are out of scope unless an ADR adds them: Azure SignalR Service (only needed past one API
instance), Key Vault, sharing Household's App Service plan or database server, emailing invite
codes (ADR-0011), decline or postpone on orders (ADR-0004), two-way texting or text commands, ruled out as a product principle (ADR-0022), text-only features
(ADR-0018).

---

## 5. Open questions

Each answer becomes an ADR before the plan changes.

| # | Question | Default until answered |
|---|---|---|
| Q4 | Review `azure-deploy-setup` as a separate PR, or keep it in PR #92? | Keep it in #92 |
| Q5 | Where do order conversations go: before iOS (A), inside the iOS stage (B), or after release (C)? See ADR-0020 | A: stage 5, before iOS |

Answered: Q1 (codes before SignalR, ADR-0016); Q2 (Basic database, ADR-0017); Q3 (codes on screen,
ADR-0017).
