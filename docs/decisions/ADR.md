# Decision Register

**Append-only.** Governed by [../PLAN.md §1](../PLAN.md#1-how-this-plan-is-governed).

- **Never edit, reorder or delete an entry.** To reverse a decision, append a new entry that names
  the old ID and says it is superseded. IDs are never reused.
- **Write the entry before** the plan edit or the code it authorizes.
- **Architectural decisions list at least three options**, each with how it works, its advantages
  and its risks, and mark one `[RECOMMENDED]`. Two are enough if the entry explains why no third is
  viable.
- **Status** is one of `Proposed` (waiting for the operator), `Accepted`, or `Superseded by ADR-XXXX`.
  A Proposed entry is accepted by appending a short entry that says so, not by editing it.
- **Marker:** `Requires Marker` means the code or SQL that carries it out cites
  `Governance-Ref: ADR-XXXX`. `Not required` means there's no code, or the code was written
  before markers were used.

**ADR-0001 to ADR-0011 were recorded retroactively** on 2026-12-12, when this register was created.
They were decided earlier in planning conversations and in PR #92; each gives the date it was
decided. Their code has no markers, and none will be added (the governance isn't retroactive).

---

## ADR-0001 — A dedicated Entra External ID tenant for Smooches

- **Recorded:** 2026-12-12T17:05:00Z (retroactive). **Decided:** 2026-12-06.
- **Status:** Accepted. **Marker:** Not required.

### Problem
Smooches needs an identity provider for email-only sign-in. The operator already runs an Entra
External ID tenant for Viziwork (Household), which is live in the App Store.

### Options
**A — Reuse the Viziwork tenant, with a separate user flow for Smooches.**
- *Advantages:* no new tenant; Smooches could reuse the tenant's existing setup.
- *Risks:* tenant-wide settings (branding, email OTP and password rules, MFA, sign-up) are shared,
  so a change for Smooches changes Viziwork's live sign-in. The user directory is shared: a person
  with both apps has one account, so deleting it in one app could remove it in the other.

**B — A new, dedicated External ID tenant.** `[RECOMMENDED]` *(chosen)*
- *Advantages:* nothing done for Smooches can affect Viziwork. The first 50,000 monthly users are free.
- *Risks:* one more tenant to administer; about 30 minutes to provision.

**C — Azure AD B2C.**
- *Risks:* Microsoft has closed B2C to new customers in favour of External ID. Not viable for new work.

### Consequence
The operator first suggested reuse. The decision changed when weighed against Viziwork being live:
reuse mainly saved redoing Google federation, which Smooches doesn't use (ADR-0002).

---

## ADR-0002 — Email-only sign-in; no Google or other social providers

- **Recorded:** 2026-12-12T17:05:00Z (retroactive). **Decided:** 2026-12-06 (operator's requirement).
- **Status:** Accepted. **Marker:** Not required.

### Decision
Entra External ID with **email one-time passcode or email + password** only. Firebase and Google
sign-in are removed.

### Options
Two candidates were considered, because the operator stated the requirement (pure Entra, no Gmail):
**A — Keep Google as an option alongside email** *(rejected: contradicts the requirement)*;
**B — Email only** *(chosen)*. A third (a different identity platform) was ruled out by the
requirement to match Household.

### Consequence
Relinking old accounts depends on the verified `email` claim (ADR-0003). The access token must carry
the optional `email` claim, or provisioning refuses new users with a 400.

---

## ADR-0003 — Relink existing Firebase data by verified email on first sign-in

- **Recorded:** 2026-12-12T17:05:00Z (retroactive). **Decided:** 2026-12-06.
- **Status:** Accepted. **Marker:** Not required.

### Problem
All existing rows are keyed by Firebase uids. Entra issues a new `oid` per user.

### Options
**A — Relink by verified email on first sign-in.** `[RECOMMENDED]` *(chosen; same as Household)*
- *Advantages:* automatic; nobody loses data; no admin work.
- *Risks:* two old accounts with one email would be ambiguous, so the API refuses to guess and
  logs a warning. It is only safe because Entra verifies email ownership.

**B — Start fresh.** *Risks:* every couple loses their history.

**C — Admin maps old to new accounts by hand.** *Risks:* manual work for every user, and easy to get wrong.

### Consequence
Only legacy (non-GUID) uids are relinked, and never an existing Entra account. Relinking rewrites
Users, Services, Reviews, Todos and UserJoins in one transaction. See F-0001 for the SQL Server
foreign-key problem this raised.

---

## ADR-0004 — "Picks up" means accepts; orders can't be declined or postponed

- **Recorded:** 2026-12-12T17:05:00Z (retroactive). **Decided:** 2026-12-06 (operator).
- **Status:** Accepted. **Marker:** Not required (not built yet; stage 3).

### Decision
The order lifecycle becomes **requested → accepted → completed → reviewed**. Your partner built the
menu, so they don't refuse items from it. Orders are wishes, not commitments: one can stay
`requested` indefinitely. There is no decline and no postpone button.

### Options
**A — Accept only** *(chosen)*. **B — Accept or decline** *(rejected by the operator: the partner
created the inventory)*. **C — Accept, decline and postpone** *(rejected: orders aren't binding, so
postponing means nothing)*.

### Consequence
The UI must never show an unaccepted order as overdue or failed.

---

## ADR-0005 — Texts go out whether or not the app is open

- **Recorded:** 2026-12-12T17:05:00Z (retroactive). **Decided:** 2026-12-06 (operator).
- **Status:** Accepted. **Marker:** Not required (stage 5).

### Decision
An opted-in user is texted for every event, even while the app is open.

### Options
**A — Always text** *(chosen)*. **B — Text only when there's no open SignalR connection**
*(rejected: needs presence tracking, and a connected tab isn't proof anyone is looking)*.
**C — Let the user choose per event** *(deferred, not rejected; could be added later)*.

---

## ADR-0006 — Upgrade React 17 to 18 before adding MSAL

- **Recorded:** 2026-12-12T17:05:00Z (retroactive). **Decided:** 2026-12-06.
- **Status:** Accepted. **Marker:** Not required. Done in commit `c0e6098`.

### Decision
React 18 first, as part of phase 1. MSAL React and the toast library expect React 18.
`@material-ui/core` v4 (React 16/17 only and unused) and `prop-types` were removed.

### Options
Only two were viable: **A — upgrade first** *(chosen)*; **B — pin an older MSAL React that
supports 17** *(rejected: it holds both MSAL and React on old versions, and the React 18
upgrade has to happen eventually anyway)*. A third (use `@azure/msal-browser`
without the React wrapper) is possible but means hand-writing what MSAL React provides.

---

## ADR-0007 — SignalR runs inside the existing API

- **Recorded:** 2026-12-12T17:05:00Z (retroactive). **Decided:** 2026-12-06.
- **Status:** Accepted. **Marker:** Required when stage 3 is built.

### Options
**A — ASP.NET Core SignalR inside the API on App Service.** `[RECOMMENDED]` *(chosen)*
- *Advantages:* $0; no new resource; the API already knows the caller from the token.
- *Risks:* works for one instance only. Scaling out needs ARR affinity or Azure SignalR Service.
  Needs WebSockets turned on in the Bicep (F-0007).

**B — Azure SignalR Service.**
- *Advantages:* scales out.
- *Risks:* free tier is 20 connections; Standard is about $49/month per unit. Not needed for one couple.

**C — Client polling.**
- *Advantages:* simplest.
- *Risks:* not live; wastes requests; wakes a serverless database (ADR-0013).

---

## ADR-0008 — Notifications come from the API's service layer after the database write

- **Recorded:** 2026-12-12T17:05:00Z (retroactive). **Decided:** 2026-12-06.
- **Status:** Accepted. **Marker:** Required when stage 3 is built.

### Options
**A — An `INotifier` called by the services after the database write, fanning out to SignalR,
then SMS and push.** `[RECOMMENDED]` *(chosen)*
- *Advantages:* order rules stay in one place; adding SMS and push later doesn't touch order code;
  a notification is only sent for a change that was actually saved.
- *Risks:* the database write and the notification aren't atomic; a crash between them loses one
  notification. Acceptable for wishes.

**B — The client sends notifications.** *Risks:* any client could fake an event for anyone.

**C — Database triggers or change tracking.** *Risks:* moves logic into SQL; much harder to test.

---

## ADR-0009 — `FK_Services_Users` gets `ON UPDATE CASCADE`

- **Recorded:** 2026-12-12T17:05:00Z (retroactive). **Decided:** 2026-12-06.
- **Status:** Accepted. **Marker:** Not required. Done in `sql/01` and `sql/02`, commit `b7b8ec8`.

### Problem
The relink (ADR-0003) changes `Users.Uid`. On SQL Server, `FK_Services_Users` with `NO ACTION`
blocks that update whichever table is updated first (F-0001).

### Options
**A — `ON UPDATE CASCADE` on the key, and update Users first, in a transaction.**
`[RECOMMENDED]` *(chosen)*
- *Advantages:* smallest schema change; Services follow automatically.
- *Risks:* a cascading key is less explicit than updating each table in code.

**B — Drop the foreign key.** *Risks:* loses integrity checking for good.

**C — Disable the constraint during the relink.** *Risks:* needs elevated rights at runtime; a
failure halfway leaves it disabled.

---

## ADR-0010 — Remove the user picker; link couples by hand until invite codes ship

- **Recorded:** 2026-12-12T17:05:00Z (retroactive). **Decided:** 2026-12-06 (operator agreed).
- **Status:** Accepted. **Marker:** Not required. Done in commit `58b9936`.

### Problem
The "link a user" dropdown listed every user, which phase 1's per-user data scoping made a privacy
leak.

### Options
**A — Remove it and link couples with `sql/manual-link-partners.sql` until stage 4.**
`[RECOMMENDED]` *(chosen)*
- *Advantages:* closes the leak now; only one couple uses the app today.
- *Risks:* every new couple needs an admin to run SQL until stage 4.

**B — Keep it until invite codes ship.** *Risks:* leaves every user's name and id visible to every user.

**C — Build invite codes inside phase 1.** *Risks:* makes the already-large phase 1 PR larger.

### Consequence
`GET /api/users` and `POST /api/userjoins` were removed. A test asserts both stay gone
(`SmoochesApiTests.No_endpoint_lists_users_and_links_cant_be_created_via_the_api`).

---

## ADR-0011 — Invite codes are shown on screen, not emailed

- **Recorded:** 2026-12-12T17:05:00Z (retroactive). **Proposed:** 2026-12-06.
- **Status:** **Proposed**, waiting for the operator (PLAN Q3). **Marker:** Required when stage 4 is built.

### Problem
The operator described the future handshake as "just like household, with a validation code
emailed". Household doesn't email its code: it shows it on screen and the inviter shares it from
their phone.

### Options
**A — Show the code on screen; the inviter shares it however they like.** `[RECOMMENDED]`
- *Advantages:* matches Household; no email service, no cost, nothing to configure.
- *Risks:* the inviter has to send it themselves.

**B — Email the code (Azure Communication Services Email).**
- *Advantages:* the code goes straight to the invitee.
- *Risks:* new resource, domain verification and deliverability work; needs the invitee's email,
  which would let anyone probe whether an address has an account.

**C — Both: show it, with an optional "email it" button.**
- *Advantages:* flexible.
- *Risks:* all of B's setup, for a convenience.

---

## ADR-0012 — Order of work: phase 1, deploy, SignalR, then Twilio and iOS

- **Recorded:** 2026-12-12T17:05:00Z. **Decided:** 2026-12-12 (operator).
- **Status:** Accepted, except the open point below. **Marker:** Not required.

### Decision
The operator said SignalR is "one of the first things we need to get right", that it need not be
added until Smooches is deployed to Azure, and that it must be worked out before the iOS app and
Twilio. So: **stage 1** (phase 1 tested locally), **stage 2** (deploy), **stage 3** (SignalR and
the order lifecycle), then **Twilio** and **iOS**.

The earlier plan ([NotificationsPlan/README.md](../../NotificationsPlan/README.md)) put invite
codes before SignalR. Because the operator ranked SignalR first, **invite codes move to stage 4**.
This part is open (PLAN Q1) and is the default until answered.

### Options
**A — Deploy first, then SignalR.** `[RECOMMENDED]` *(chosen)*
- *Advantages:* SignalR is added to an environment already known to work, so deployment problems
  and WebSocket problems can't be confused.
- *Risks:* SignalR waits on deployment work.

**B — SignalR before deploying.**
- *Advantages:* live updates sooner (they work locally).
- *Risks:* the first deploy then carries two kinds of change at once.

**C — Twilio or iOS before SignalR.**
- *Risks:* both need the notifier and the `accepted` status that stage 3 creates (ADR-0004,
  ADR-0008), so they'd be built twice.

---

## ADR-0013 — Basic tier for the Smooches Azure SQL database, as a Bicep parameter

- **Recorded:** 2026-12-12T17:05:00Z. **Proposed:** 2026-12-12.
- **Status:** **Proposed**, waiting for the operator (PLAN Q2). **Marker:** Required on the Bicep
  parameter (step 2.1).

### Problem
[infra/main.bicep](../../infra/main.bicep) creates a General Purpose **serverless** database
(1 vCore, minimum 0.5, pauses after 60 idle minutes). It is billed for every second it's awake,
and each use keeps it awake at least another hour. A couple using the app a few times a day could
keep it awake 3–4 hours a day, about **$25–30/month**. Each wake-up also takes up to a minute (F-0006).

### Options
**A — Basic (5 DTU, 2 GB), as a Bicep parameter defaulting to Basic.** `[RECOMMENDED]`
- *Advantages:* flat ~$4.90/month; always on, so no slow first load; same as Household. Switching to
  serverless later is an online change that keeps the data, and becomes a one-word parameter change.
- *Risks:* 2 GB limit and small compute; fine for a few couples.

**B — Keep serverless.**
- *Advantages:* scales up on its own.
- *Risks:* the cost and wake-up delay above.

**C — Azure's free SQL database offer (serverless with the free limit).**
- *Advantages:* $0.
- *Risks:* about 55 active hours a month at 0.5 vCore, then the database pauses until next month.
  The offer's current terms still need checking.

---

## ADR-0014 — Adopt plan governance with an append-only decision log

- **Recorded:** 2026-12-12T17:05:00Z. **Decided:** 2026-12-12 (operator).
- **Status:** Accepted. **Marker:** Not required.

### Decision
The operator asked for a plan Claude implements and keeps, changed only with justification, with
provenance for every change in an append-only log, "similar to the way governance works in Viziwork
(Household), and in BusinessAnalytics". So: [PLAN.md](../PLAN.md) (with its rules in §1), this
register, and [FINDINGS.md](../FINDINGS.md).

### Options
**A — A plan, an ADR register and a findings register in `docs/`, with the rules in the plan.**
`[RECOMMENDED]` *(chosen)*
- *Advantages:* the same shape as Household, scaled to a two-person app; a new session can pick up
  from the files alone.
- *Risks:* it only works if every session follows it. The root `CLAUDE.md` points new sessions here.

**B — Copy Household's full governance specification, including provenance registration and
build-enforced markers.**
- *Risks:* more process than this app needs today. Parts can be adopted later by ADR.

**C — Keep decisions in the existing `NotificationsPlan/README.md` table.**
- *Risks:* that table is edited in place, so it has no history; exactly what's being replaced.

### Consequence
The `NotificationsPlan/` documents stay the design reference. Where they conflict with this register,
the register wins.

---

## ADR-0015 — Every new design decision gets a published page

- **Recorded:** 2026-12-12T18:10:00Z. **Decided:** 2026-12-12 (operator: "Automatically create an
  artifact on any new design decisions").
- **Status:** Accepted. **Marker:** Not required.

### Decision
From ADR-0016 on, every new ADR that makes a **design decision** gets its own page, created
automatically without asking: a Claude Doc on claude.ai titled `Smooches ADR-XXXX: <title>`.
- **Counts as a design decision:** architecture, data model or schema, API contract, UI, infrastructure
  or cost, and the order of work.
- **Doesn't get a page:** entries that only record acceptance of an earlier proposal, changes to these
  governance rules, and findings.

The page has the decision, why, the options considered, what changes in the plan, and its provenance
(what it supersedes). The page is created **before** the ADR entry, so the entry can record its link
in a `Page:` line. The entry in this file stays the record of truth; if the two ever differ, this file wins.

Pages start private to the operator. Claude can't share them; the operator shares them from claude.ai
if they want to.

### Options
**A — One Claude Doc per decision, linked from its ADR entry.** `[RECOMMENDED]` *(chosen)*
- *Advantages:* each decision has a readable page that can be commented on and shared on its own;
  the link in the ADR makes it findable from the repo.
- *Risks:* the page is editable, so it could drift from the log. Mitigated by the "this file wins" rule.

**B — One living "decision register" page, updated with each decision.**
- *Advantages:* one link to share.
- *Risks:* each update rewrites a shared page, so the page has no provenance of its own; a single
  decision can't be shared or discussed alone.

**C — A static HTML page per decision.**
- *Advantages:* can't be edited, so it can't drift.
- *Risks:* no comments, which loses the point of sharing a decision for discussion.

---

## ADR-0016 — Order of work: invite codes, then SignalR, then iOS with Twilio during its testing

- **Recorded:** 2026-12-12T18:10:00Z. **Decided:** 2026-12-12 (operator).
- **Status:** Accepted. Supersedes the ordering part of ADR-0012 (SignalR before invite codes; Twilio
  as a stage before iOS). ADR-0012's "deploy before SignalR" still stands. **Marker:** Not required.
- **Page:** [Smooches ADR-0016](https://claude.ai/artifact/YFkk5zseqFZrW5a2LKEAkV)

### Decision
The operator: "Let's say invite codes are first, then signal r. We'll need to gate the iOS app on
signal r working. Twilio should come during the iOS testing phase not before."

After stage 1 (phase 1 tested locally) and stage 2 (deploy):
- **Stage 3:** partner invite codes.
- **Stage 4:** SignalR and the order lifecycle, including the `PartnerLinked` event.
- **Stage 5:** the iOS app. Its first step is a gate: **SignalR works in production**. Twilio is built
  and tested during stage 5's testing phase. Opening the Twilio account and starting toll-free
  verification is the first step of stage 5, because verification takes days; nothing is built for
  Twilio before the testing phase.

### Options
**A — Codes, SignalR, then iOS with Twilio inside its testing.** `[RECOMMENDED]` *(chosen)*
- *Advantages:* the operator's priorities; the iOS app copies an event format already proven in
  production; texts are tested on the same real phones as the app.
- *Risks:* the iOS app waits for two stages.

**B — Keep ADR-0012's order: SignalR, codes, Twilio, iOS.**
- *Advantages:* live updates sooner.
- *Risks:* the `PartnerLinked` event is added after the fact; texts are tested separately from the app.

**C — Twilio before iOS (right after SignalR).**
- *Risks:* ruled out by the operator; texts belong with phone testing.

---

## ADR-0017 — The operator accepts the register, including ADR-0011 and ADR-0013

- **Recorded:** 2026-12-12T18:10:00Z. **Decided:** 2026-12-12 (operator: "I accept the decision
  register and database. Basic database is fine for this right now.").
- **Status:** Accepted. **Marker:** Not required (an acceptance record; no page per ADR-0015).

### Decision
- **ADR-0001 to ADR-0014 are accepted as recorded.** That includes the two that were Proposed:
  - **ADR-0011** (invite codes shown on screen, not emailed). This closes PLAN Q3.
  - **ADR-0013** (a Basic database as a Bicep parameter). This closes PLAN Q2 and unblocks step 2.1.
- "Right now" is noted: moving to serverless later is an online change (ADR-0013 option B) and would
  get its own ADR.

### Options
None: this records the operator's acceptance of entries that already list their options.

---

## ADR-0018 — Texts mirror in-app notifications, behind a feature flag

- **Recorded:** 2026-12-12T18:40:00Z. **Decided:** 2026-12-12 (operator).
- **Status:** Accepted. Refines ADR-0008 and `NotificationsPlan/4-Twilio-SMS.md`; keeps ADR-0005;
  relaxes ADR-0016 (Twilio no longer gates the App Store release). **Marker:** Requires Marker (the
  notifier's settings check and the feature flag).
- **Page:** [Smooches ADR-0018](https://claude.ai/artifact/HiHezw3sm25Ws9A9ApXnZ5)

### Decision
The operator: texts let users receive "the notifications that are currently sent via the app over
text, and … fun extra app interactions, but nothing that won't also be available inside the app."
- **Parity:** every text matches a notification or event that also appears in the app. Fun extras
  (playful wording, emoji, nudges) are allowed only when the same thing appears in the app.
- **Off the release path:** Twilio defaults to the iOS testing phase (ADR-0016) but may move after
  the App Store release without a new ADR.
- **Feature flag:** a server setting (`Features:Sms`) plus valid Twilio settings. When either is
  missing, the text channel isn't registered, the API reports `smsAvailable: false` on `GET /api/me`,
  and the apps hide the setting. Saved text preferences are kept but ignored.
- **Settings:** per user, **Receive notifications** (in-app alerts and push) and **Receive text
  messages** (shown only when `smsAvailable`). Turning notifications off stops alerts, not live data
  refresh. Per-event choices (the existing `SmsPrefs` idea) sit under each.
- **Dispatch:** the order code makes one notify call with the message's parameters (event type,
  recipient, partner name, service, order link). The notifier reads the recipient's settings and calls
  each channel that is on; each channel words the message from a template per event type.

### Options
**A — Optional mirror channel behind a flag, one settings-driven notifier.** `[RECOMMENDED]` *(chosen)*
- *Advantages:* Twilio can ship any time; one place decides who gets what; the apps never touch Twilio.
- *Risks:* both flag states need tests.

**B — Texting as a core, always-available channel.**
- *Risks:* the release waits on carrier verification; an outage is visible to everyone.

**C — Text-only features (for example, ordering by reply).**
- *Risks:* breaks parity; needs two-way texting (ADR-0019); the iOS app would lack features.

---

## ADR-0019 — Texts are one-way; replies are pointed back to the app

- **Recorded:** 2026-12-12T18:40:00Z. **Decided:** 2026-12-12 (operator: "Would Twilio allow users
  to respond to the message? Not right now. Instead it could point them back at the app to leave a
  message in app for the order.").
- **Status:** Accepted. **Marker:** Requires Marker (the inbound webhook's auto-answer).
- **Page:** [Smooches ADR-0019](https://claude.ai/artifact/4pycaQjXH7QFkTTzGrM4uR)

### Decision
Twilio can receive replies through the inbound webhook; Smooches doesn't treat them as conversation.
- **STOP / START / HELP:** handled by Twilio's Advanced Opt-Out (carriers require it). STOP also turns
  off **Receive text messages** in the app (already in `4-Twilio-SMS.md`).
- **Any other reply:** one automatic answer, "Smooches can't read text replies. To message <partner>
  about <service>, open the order: <link>". At most one per number every few hours, so automated
  senders can't loop. The reply's text is never stored, and a test asserts it.
- **Every text** ends with a link to its order (the order page on the web; the app on iOS).

### Options
**A — One-way, with an automatic answer linking to the order.** `[RECOMMENDED]` *(chosen)*
- *Advantages:* conversations stay in the app; a reply is never silently lost.
- *Risks:* one more webhook path to test.

**B — One-way; other replies silently ignored.**
- *Risks:* the reply disappears with no answer; the sender may think their partner read it.

**C — Two-way: replies become order messages.**
- *Risks:* conversations split across two places; guessing which order a reply means; more carrier
  compliance. Could be revisited by a new ADR once ADR-0020 exists.

---

## ADR-0020 — Order conversations: messages on an order, in the app

- **Recorded:** 2026-12-12T18:40:00Z. **Decided:** 2026-12-12 (operator: "Conversations actually
  sound like a new feature. Better to capture that behavior now.").
- **Status:** the feature is **Accepted**; its placement in the plan is **Proposed** (PLAN Q5).
  **Marker:** Requires Marker (schema script and service).
- **Page:** [Smooches ADR-0020](https://claude.ai/artifact/QZjfb6sVM9jxeD4CAQNwtG)
- **Design:** [NotificationsPlan/6-Order-Conversations.md](../../NotificationsPlan/6-Order-Conversations.md)

### Decision
Each order has its own conversation between the two partners, in the app. This is where texts point
(ADR-0019).
- Only the two people on the order can read or post; anyone else gets 404.
- Text and emoji, up to 500 characters; no attachments at first.
- Open at any time, including after completion. After an unlink, messages stay with their orders.
- Live via a SignalR event `OrderMessagePosted`; the partner is notified through the notifier,
  following their settings (ADR-0018).
- A text never carries the message: "Sam sent you a message about Back rub" plus the order link.
- New table `OrderMessages`; the first-sign-in relink must update its author column (F-0001).
- Not in the first version: edit or delete, read receipts, typing indicators.

### Placement options (Proposed)
**A — Its own stage after SignalR, before the iOS gate.** `[RECOMMENDED]`
- *Advantages:* iOS ports one finished feature set; text links always have a destination.
- *Risks:* iOS starts one stage later.

**B — Inside the iOS stage, for web and iOS together.**
- *Risks:* a new feature mixed into a port; the iOS stage gets large.

**C — After the App Store release, with Twilio.**
- *Advantages:* iOS sooner.
- *Risks:* added to two apps after the fact; texts need an interim destination.

It can't come before stage 4 (it needs SignalR). The plan uses A until Q5 is answered.

---

## ADR-0021 — Text settings: a nudge, the full notification, or no texts

- **Recorded:** 2026-12-12T19:05:00Z. **Decided:** 2026-12-12 (operator: "the text settings should
  be: simply notify me of a new message in the app, text me the notification, or don't notify me via
  text").
- **Status:** Accepted. Supersedes ADR-0018's on/off **Receive text messages** switch and the
  per-event text choices (`SmsPrefs`) in `NotificationsPlan/4-Twilio-SMS.md`. The rest of ADR-0018
  stands. **Marker:** Requires Marker (the setting's schema and the text channel's mode check).
- **Page:** [Smooches ADR-0021](https://claude.ai/artifact/PUfBLmEsy6jyZzUtGXykTi)

### Decision
One setting, `SmsMode`, with three values:
- **0 — Don't text me** (the default): nothing is sent.
- **1 — Just tell me there's something new in the app:** a nudge with a link and no details (no
  names, services or messages), e.g. "You have something new in Smooches 💋 <link>". One nudge covers
  everything new until the person opens the app or 30 minutes pass, whichever is first. *The
  30-minute limit is Claude's addition, not the operator's; changing it needs no new ADR, only a
  note in the plan.*
- **2 — Text me the notification:** the same words as the in-app notification, plus the order link.

Modes 1 and 2 need a verified phone and the carrier opt-in consent; the opt-in time is still recorded.
STOP sets the mode to 0. The whole setting is hidden unless `smsAvailable` (ADR-0018). A conversation
message's text is never sent in either mode (ADR-0020). **Receive notifications** (in-app and push)
stays separate.

Schema: `SmsMode TINYINT NOT NULL DEFAULT 0` on `Users`, in place of `SmsOptIn BIT` and `SmsPrefs`.

### Options
**A — One three-way choice: nudge, full notification, or none.** `[RECOMMENDED]` *(chosen)*
- *Advantages:* simple; the nudge keeps details off the lock screen.
- *Risks:* can't text some events and not others.

**B — On/off (ADR-0018 as first written).**
- *Risks:* no private option; details always reach the lock screen.

**C — A grid of event × detail level.**
- *Risks:* more settings than a two-person app needs; harder to explain.

---

## ADR-0022 — No two-way texting: the game lives in the app

- **Recorded:** 2026-12-12T19:20:00Z. **Decided:** 2026-12-12 (operator).
- **Status:** Accepted. Supersedes only ADR-0019's note that two-way texting "could be revisited";
  the rest of ADR-0019 stands. **Marker:** Requires Marker (the inbound webhook, where replies are
  refused as input).
- **Page:** [Smooches ADR-0022](https://claude.ai/artifact/2oJ2DwTLMnPHXKMJP4JTB6)

### Decision
Inbound texts are never input to Smooches: no ordering, accepting or messaging by text, now or later.
The only inbound effect is opt-out sync (STOP sets `SmsMode` to 0, ADR-0021). Every other reply gets
ADR-0019's one automatic pointer back to the app.

The operator's reason: "I can't think of a good argument to have the user text the api. Then it
becomes like they are just texting the other person. The whole 'game' of 'their smooches driver' is
gone. We can also do that without the app."

**Product principle recorded here:** Smooches is a game in which your partner is your Smooches
driver. Texts and push notifications *announce* moves; moves are made only in the app. A feature that
lets the game be played outside the app works against the product, even if it's technically easy.

### Options
**A — Never: texts announce, the app is where you play.** `[RECOMMENDED]` *(chosen)*
- *Advantages:* keeps the "driver" game intact; one place for every move and conversation.
- *Risks:* someone who only reads texts has to open the app to respond.

**B — Leave it open for later (ADR-0019 as written).**
- *Risks:* keeps open a question the operator has answered.

**C — Limited text commands (for example, reply ACCEPT).**
- *Risks:* turns the game into a text exchange; breaks parity (ADR-0018); adds command parsing and
  compliance work.
