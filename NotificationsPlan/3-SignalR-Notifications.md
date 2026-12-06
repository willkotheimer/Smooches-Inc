# 3 — Order lifecycle + SignalR notifications

[← 2 Partner invite codes](2-Partner-Invite-Codes.md) · [Index](README.md) · Next: [4 — Twilio SMS](4-Twilio-SMS.md)

The aim: **nobody has to refresh.** When your partner orders from you, you get a toast and your list
updates. When they accept your order, you get a toast and its status changes.

## 1. Order lifecycle (adds `accepted`)

```
 requested ──accept──► accepted ──complete──► completed ──review──► reviewed
```

**There's no decline and no postpone.** Your partner built the menu you're ordering from, so they don't
refuse items from it. Orders are wishes, not commitments: one can stay in `requested` for as long as it
takes. The UI must never present an unaccepted order as overdue or failed.

Schema `Smooches.UI/sql/04-order-accepted.sql`:
```sql
ALTER TABLE dbo.Todos ADD AcceptedTime NVARCHAR(64) NULL;   -- matches the existing string time columns
UPDATE dbo.Todos SET Status = 'completed' WHERE CompletedTime IS NOT NULL AND CompletedTime <> '';
UPDATE dbo.Todos SET Status = 'requested' WHERE Status IN ('pending', '') OR Status IS NULL;
```

**State changes move out of the generic PATCH into named endpoints.** The service enforces who can
make each change and from which state:

| Endpoint | Who | From → To | Notifies |
|---|---|---|---|
| `POST /api/todos` `{ taskId }` | requester | — → `requested` | **assignee**: `OrderPlaced` |
| `POST /api/todos/{id}/accept` | assignee | `requested` → `accepted` | **requester**: `OrderAccepted` ("picked up") |
| `POST /api/todos/{id}/complete` | assignee | `accepted` → `completed` | **requester**: `OrderCompleted` (and a prompt to review) |
| `POST /api/reviews` | requester | `completed` → reviewed | **assignee**: `ReviewReceived` |

On create, the server sets `RequesterId = me`, `Uid = my partner`, `Status = requested` and
`RequestedTime = now`, and checks that `taskId` is one of the partner's **active** services. The
`PATCH /api/todos/{id}` endpoint keeps only `hidden`.

Web: [ToDosCard.tsx](../Smooches.UI/src/Components/Cards/ToDosCard.tsx) gets **Accept** and then
**Mark done** buttons. [RequestCard.tsx](../Smooches.UI/src/Components/Cards/RequestCard.tsx) shows a
status chip: *Requested → Accepted → Done*. Update `TodoDataHelper` and `LeaderboardDataHelper`, plus
their tests, for the new status.

## 2. The notifier abstraction

```csharp
// Services/Notifications/INotifier.cs
public record AppNotification(string Type, string ToUid, string Title, string Body, object Data);
public interface INotifier { Task NotifyAsync(AppNotification n, CancellationToken ct = default); }

// Services/Notifications/CompositeNotifier.cs: fans out to every registered INotificationChannel,
// catches and logs each channel's failures. A failed notification must never fail the order.
```

`ToDoService`, `ReviewService` and `PartnershipService` take an `INotifier` and call it **after**
`SaveChangesAsync` succeeds. Unit tests use a fake notifier to check that "accept notifies the requester,
not the assignee".

## 3. SignalR server

**No new package is needed**: SignalR is part of ASP.NET Core.

```csharp
// Hubs/NotificationsHub.cs
[Authorize]
public class NotificationsHub : Hub { }   // server → client only; no client-callable methods yet

// Program.cs
builder.Services.AddSignalR();
builder.Services.AddSingleton<IUserIdProvider, OidUserIdProvider>();  // Context.UserIdentifier = "oid" claim
...
app.MapHub<NotificationsHub>("/hubs/notifications");

// In AddJwtBearer: browsers can't set headers on WebSockets, so read the token from the query string
o.Events = new JwtBearerEvents {
    OnMessageReceived = ctx => {
        var token = ctx.Request.Query["access_token"];
        if (!string.IsNullOrEmpty(token) && ctx.HttpContext.Request.Path.StartsWithSegments("/hubs"))
            ctx.Token = token;
        return Task.CompletedTask;
    }
};
```

```csharp
// Services/Notifications/SignalRChannel.cs
await _hub.Clients.User(n.ToUid).SendAsync("notify", n, ct);
```

`Clients.User(uid)` reaches **every** open tab and device for that user, so no group bookkeeping is
needed. `Users.Uid` is the Entra oid (from phase 1), so the oid claim lines up with it directly.

**CORS:** the JS client sends credentials during negotiate. Add `.AllowCredentials()` to the existing
policy (it already lists explicit origins, which `AllowCredentials` requires).

**Infra ([main.bicep](../infra/main.bicep)):** in the API's `siteConfig`, set
`webSocketsEnabled: true`. That's all for one instance. **If you scale out to 2+ instances**, add a
Free-tier `Microsoft.SignalRService/signalR` resource and change `AddSignalR()` to
`AddSignalR().AddAzureSignalR(connStr)`. No other code changes.

Note: App Service **F1 allows only 5 concurrent WebSockets**, which is fine for a demo couple. B1 has
far more.

## 4. Event contract (shared by web and RN)

```ts
// Smooches.UI/src/realtime/events.ts (copy to RN as-is)
export type NotificationType =
  | 'OrderPlaced' | 'OrderAccepted' | 'OrderCompleted'
  | 'ReviewReceived' | 'PartnerLinked' | 'PartnerUnlinked';

export interface AppNotification {
  type: NotificationType;
  title: string;            // "New order 💋"
  body: string;             // "Sam ordered Back rub"
  data: { todoId?: string; serviceName?: string; fromName?: string; at: string };
}

// What each event invalidates in React Query
export const invalidates: Record<NotificationType, string[][]> = {
  OrderPlaced:     [['todos'], ['todoCounts']],
  OrderAccepted:   [['todos']],
  OrderCompleted:  [['todos'], ['completedUnreviewed'], ['taskLeaderboard']],
  ReviewReceived:  [['reviews'], ['taskLeaderboard']],
  PartnerLinked:   [['partner'], ['services']],
  PartnerUnlinked: [['partner'], ['services']],
};
```

**Events are hints. The database is the source of truth.** The client never applies the payload to
its cache directly. It invalidates the affected queries and refetches, so a missed or duplicated event
can't leave it in the wrong state.

## 5. Web client

- Add `@microsoft/signalr`.
- New `src/realtime/useNotifications.ts`, mounted once in [App/index.tsx](../Smooches.UI/src/App/index.tsx)
  after sign-in:
  ```ts
  const conn = new HubConnectionBuilder()
    .withUrl(`${apiOrigin}/hubs/notifications`, { accessTokenFactory: getAccessToken })
    .withAutomaticReconnect()
    .build();
  conn.on('notify', (n: AppNotification) => {
    invalidates[n.type].forEach((key) => queryClient.invalidateQueries(key));
    toast(n.title, n.body);
  });
  conn.onreconnected(() => queryClient.invalidateQueries());  // catch up on anything missed while offline
  ```
- **Toasts:** use a small `Toaster` in `src/ui/` (or `sonner` once the app is on React 18). Clicking a
  toast opens the relevant page.
- **Optional:** when the tab is hidden, also show a browser `Notification` (ask permission on first
  link, not on page load).
- Unread badge on the navbar: the number of `requested` orders assigned to me, from React Query data
  (no new endpoint).

## 6. Tests

- Unit: each state-change rule (wrong user → 404, wrong state → 409) and who gets notified.
- Integration: start the test host, connect a real `HubConnection` as user B through the test auth
  scheme, `POST /api/todos` as user A, and assert B receives `OrderPlaced` within 2 seconds.
  `Microsoft.AspNetCore.SignalR.Client` works against `WebApplicationFactory` via
  `HttpMessageHandlerFactory`.
- Manual: two browsers (normal plus private window) signed in as the two partners, side by side.

## Done when

- With two windows open, ordering, accepting and completing update the other window **with no refresh**
  and show a toast.
- Closing the laptop lid and reopening it reconnects and catches up on its own.
