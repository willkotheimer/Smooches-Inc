# 4 — Twilio SMS notifications *(later)*

[← 3 SignalR notifications](3-SignalR-Notifications.md) · [Index](README.md) · Next: [5 — React Native notes](5-React-Native-Notes.md)

Postmates-style texts: *"💋 Sam ordered Back rub from you. Open Smooches → https://…"*. This is a second
`INotificationChannel` alongside SignalR (phase 3), so **none of the order code changes**.

## Rules added 2026-12-12 (these win over anything below)

- **Texts mirror the app ([ADR-0018](../docs/decisions/ADR.md)).** Every text matches something
  that also appears in the app, so nothing is text-only. Twilio is never required for the App Store
  release.
- **Behind a feature flag.** The text channel exists only when `Features:Sms` is on and the Twilio
  settings are valid. `GET /api/me` reports `smsAvailable`; when it's false the apps hide **Receive
  text messages**. **Receive notifications** (in-app and push) is a separate setting, built with SignalR.
- **Three-way text setting ([ADR-0021](../docs/decisions/ADR.md)).** `SmsMode`: 0 don't text me
  (default), 1 a nudge ("You have something new in Smooches 💋 <link>", no details, one per 30 minutes
  or until the app is opened), 2 the full notification. It replaces `SmsOptIn` and the per-event
  `SmsPrefs` below; STOP sets it to 0.
- **One notify call.** The order code passes the message parameters once; the notifier checks the
  recipient's settings and calls each enabled channel, which words the message from a template per event.
- **One-way ([ADR-0019](../docs/decisions/ADR.md)).** STOP, START and HELP are handled by Twilio, and
  STOP is synced to the setting. Any other reply gets one rate-limited automatic answer pointing to the
  order in the app; its text is never stored. Every text ends with the order's link.
- **Never two-way ([ADR-0022](../docs/decisions/ADR.md)).** Inbound texts are never input: no
  ordering, accepting or messaging by text. Smooches is a game in which your partner is your driver;
  texts announce moves, and moves happen in the app.
- **Messages ([ADR-0020](../docs/decisions/ADR.md)).** For `OrderMessagePosted`, a text says that a
  message arrived, never what it says.

## Start this early: carrier registration takes time

Start this at the beginning of the iOS stage (plan step 6.1), not before.

US carriers block unregistered application-to-person (A2P) SMS. Pick one route and start it early:

| Route | Good for | Notes |
|---|---|---|
| **Toll-free number + toll-free verification** | Low volume, a personal app | Usually the simplest and fastest for a small sender. Recommended here. |
| 10DLC local number + A2P brand/campaign registration | Higher volume | Brand and campaign vetting, plus a monthly campaign fee. |

Both routes need a public privacy policy and opt-in wording (screenshots of the opt-in checkbox). Check
current Twilio pricing and processing times before choosing.

## Data `Smooches.UI/sql/05-sms.sql`

```sql
ALTER TABLE dbo.Users ADD
    PhoneE164        NVARCHAR(20)  NULL,   -- +15551234567
    PhoneVerifiedAt  DATETIME2(3)  NULL,
    SmsOptIn         BIT           NOT NULL DEFAULT 0,
    SmsOptInAt       DATETIME2(3)  NULL,
    SmsPrefs         NVARCHAR(200) NULL;   -- JSON: which event types to text, e.g. ["OrderPlaced","OrderAccepted"]
```

Never return the partner's phone number from any endpoint.

## Phone verification (Twilio Verify)

```
POST /api/me/phone          { phone }        -> sends a code via Twilio Verify
POST /api/me/phone/verify   { phone, code }  -> sets PhoneE164 + PhoneVerifiedAt
PUT  /api/me/sms            { optIn, prefs } -> requires a verified phone
DELETE /api/me/phone                         -> clears phone and opt-in
```

Twilio Verify handles code generation, expiry and retry limits. Add `AddRateLimiter` on `POST
/api/me/phone` to protect against SMS-pumping fraud. In the Twilio console, also turn on **Verify Fraud
Guard** and limit allowed countries to the US.

## Sending

```csharp
// Services/Notifications/SmsChannel.cs
// 1. Look up the recipient: verified phone, opted in, and this n.Type is in their prefs. Otherwise return.
// 2. Enqueue to an in-process Channel<SmsJob>. A BackgroundService sends it through the Twilio
//    Messaging Service. The HTTP request never waits on Twilio, and a Twilio outage never fails an order.
```

- Package: `Twilio`. Settings: `Twilio__AccountSid`, `Twilio__AuthToken` and
  `Twilio__MessagingServiceSid`, stored as App Service settings, or in **Key Vault** (the planned
  hardening step) with Key Vault references.
- Use a **Messaging Service** rather than a bare number: it gives built-in STOP/HELP handling (Advanced
  Opt-Out) and room to add more sender numbers later.
- **Inbound webhook** `POST /api/twilio/inbound` (`[AllowAnonymous]`, **validate `X-Twilio-Signature`**).
  When a message arrives with `OptOutType = STOP`, set `SmsOptIn = 0` so the app's settings match the
  carrier's.
- **Status callback** (optional): log delivery failures. If a number keeps failing, turn its opt-in off.
- **Quiet hours** (optional, later): hold non-urgent texts between 10pm and 8am local time.

**Texts go out whenever the user has opted in, even if the app is open.** This is deliberate (decided
2026-12-04): it matches Postmates, and it means no presence tracking is needed.

Default prefs: text for `OrderPlaced` and `OrderAccepted` only. Completed, review and partner events
stay in-app.

## Web

The settings page gets a **Text notifications** card: phone input, then a code, then an opt-in checkbox
with the required consent text ("Msg & data rates may apply. Reply STOP to opt out."), then per-event
toggles.

## Done when

- A verified, opted-in user gets a text within seconds when their partner orders from them or accepts
  their order.
- Replying STOP turns the opt-in off in the app.
- Turning Twilio off (bad credentials) still lets orders succeed, and the failure shows up in the logs.
