# 5 — React Native port notes

[← 4 Twilio SMS](4-Twilio-SMS.md) · [Index](README.md)

Phases 1–3 are designed so an Expo app is a **new client only**, with no API changes. Household's
`HouseholdApp.mobile` is the template: Expo SDK 57 with `expo-auth-session`.

## What carries over as-is

| Concern | Web | React Native |
|---|---|---|
| Sign-in | MSAL redirect | `expo-auth-session` auth code + PKCE against the **same** app registration (copy `SignInScreen.tsx`, `auth/config.ts` and `secureTokenStore.ts` from Household). Redirect `smooches://auth` is registered in phase 1. |
| First sign-in | `POST /api/me/provision` | Same call. |
| API calls | `Authorization: Bearer` | Same. |
| Data | React Query hooks | Same hooks. Only `getAccessToken()` differs (SecureStore + refresh token). |
| Realtime | `@microsoft/signalr` | **Same package** (WebSocket transport works in RN). Same `events.ts` contract and `invalidates` map. |
| Partner code | Typed in | Typed in, plus a **share sheet** (`Share.share`) to text the code to your partner. |

**Tip:** while building phases 1–3, keep `src/realtime/events.ts`, `src/types.ts` and the
`src/data/*` hooks free of DOM and router imports, so they can be copied or moved into a shared package
unchanged.

## What's new for mobile

**SignalR only works while the app is open.** When the app is backgrounded, the OS suspends the socket.

- `AppState` → `active`: restart the connection if needed, and `invalidateQueries()` to catch up.
- When backgrounded or closed: **push notifications** handle the alert.
  - `expo-notifications` gets an Expo push token. The client registers it with
    `POST /api/me/devices { token, platform }`, stored in a new `DeviceTokens` table. Remove it on sign-out.
  - The API adds a `PushChannel : INotificationChannel` that posts to the Expo Push API. **This plugs
    into the same `INotifier` fan-out**, so the order code doesn't change.
  - Tapping a push opens the order (`data.todoId` → deep link `smooches://orders/{id}`).
- Push and SMS are separate opt-ins, and both always send (the same rule as SMS while the app is open:
  no presence logic). If getting both feels noisy, the user switches one off in settings.
