# Smooches — Entra Auth, Partners, Live Notifications & SMS (Plan)

> **Since 2026-12-12, the order of work, its status and all decisions are kept in
> [docs/PLAN.md](../docs/PLAN.md) and the append-only [docs/decisions/ADR.md](../docs/decisions/ADR.md)
> (ADR-0014).** These phase documents remain the feature designs. Where they disagree with the
> register, the register wins. In particular, the order is invite codes, then SignalR, then the iOS app with Twilio during its testing (ADR-0016).

The feature designs for this round of work, one phase per PR. Phase 1 is built (PR #92).

## Goals

1. **No refresh.** When your partner orders from you, or accepts your order, you see it right away
   with a notification.
2. **Entra-only sign-in.** Microsoft Entra External ID with email sign-in only: **no Google / Gmail**.
   Same approach as Household (Viziwork).
3. **Significant-other link by invite code.** Replaces "pick a user from the list of everyone". It uses
   Viziwork's handshake: one person makes a short code, the other enters it.
4. **React Native later.** Every API, auth and realtime choice must also work from Expo.
5. **SMS later (Twilio).** Postmates-style texts when something is ordered or accepted.

## Decisions made

| Question | Decision |
|---|---|
| What does "picks up" mean? | The partner **accepts** the order. This adds an `accepted` status between requested and completed. |
| Existing Firebase-keyed data | **Relink by email** on each user's first Entra sign-in (as Household did). |
| Identity provider | Entra External ID, **email one-time passcode or email + password only**, no social providers. |
| Realtime transport | ASP.NET Core **SignalR**, running inside the existing App Service. |
| Where notifications come from | **The API's service layer, after the database write.** The client never sends notifications. |
| Declining an order | **No.** Your partner built the menu, so they don't refuse items from it. Orders are wishes, not commitments: one can stay in `requested` for as long as it takes. No decline and no postpone button. |
| Texts while the app is open | **Yes, always (if opted in).** No presence tracking. |
| React 18 | **Upgrade first**, as step 0 of phase 1, ahead of MSAL. |
| Entra tenant | **A new, dedicated External ID tenant** for Smooches. Don't share Viziwork's (it's live in the App Store). See [1-Entra-Auth.md](1-Entra-Auth.md#1-entra-setup-portal-one-time). |

## Phases (one PR each, in order)

| # | Phase | Depends on | Doc |
|---|---|---|---|
| 1 | Entra-only auth plus server-side identity, with relink by email | — | [1-Entra-Auth.md](1-Entra-Auth.md) |
| 2 | Partner handshake with invite codes (replaces `UserJoins`) | 1 | [2-Partner-Invite-Codes.md](2-Partner-Invite-Codes.md) |
| 3 | Order lifecycle (`accepted`) plus SignalR notifications | 1, 2 | [3-SignalR-Notifications.md](3-SignalR-Notifications.md) |
| 4 | Twilio SMS notifications *(later)* | 3 | [4-Twilio-SMS.md](4-Twilio-SMS.md) |
| — | React Native port notes | 1–3 | [5-React-Native-Notes.md](5-React-Native-Notes.md) |
| — | Order conversations (ADR-0020) | 3 | [6-Order-Conversations.md](6-Order-Conversations.md) |

Phase 1 is also a **security fix**. Today every endpoint trusts a `uid` sent by the client
(`GET /api/todos?uid=…`, `GET /api/users` returns everyone). After phase 1 the API decides who the
caller is from the verified token, and returns only the caller's data and their partner's.

## How the pieces fit

```
 Web (MSAL) / RN (expo-auth-session)
        │  Bearer <Entra access token>
        ▼
 ┌──────────────── SmoochesApp (App Service) ─────────────────┐
 │ Controllers ─► Services ─► Repositories ─► Azure SQL        │
 │                  │                                          │
 │                  └─► INotifier (fan-out)                    │
 │                        ├─ SignalRNotifier  ─► /hubs/notifications ─► open web/RN clients
 │                        ├─ SmsNotifier      ─► Twilio (phase 4)
 │                        └─ PushNotifier     ─► Expo push (RN, later)
 └─────────────────────────────────────────────────────────────┘
```

`INotifier` is added in phase 3 with only the SignalR implementation. SMS and push are added later
without touching the order code.

## Branching

Merge `azure-deploy-setup` first: phases 1 and 3 change [infra/main.bicep](../infra/main.bicep) and the
deploy workflow. Then branch each phase from `main`.

## Open questions

None right now. All four earlier questions are answered in the table above.
