# 6 — Order conversations

[← 5 React Native notes](5-React-Native-Notes.md) · [Index](README.md)

Each order gets a short conversation between the two partners, inside the app. Texts point people
here instead of taking replies ([ADR-0019](../docs/decisions/ADR.md)), so everything said about an
order stays in one place. Decided in [ADR-0020](../docs/decisions/ADR.md). Needs SignalR (stage 4).

## Rules

| Rule | Detail |
|---|---|
| Who can read and post | Only the order's two participants (`RequesterId` and `Uid` on the Todo). Anyone else gets 404, the same as for the order itself. |
| Message content | Plain text and emoji, 1–500 characters, trimmed. No attachments in the first version. |
| When | Any time, whatever the order's status, including after it's completed or reviewed. |
| After an unlink | Messages stay with their orders, as orders and reviews do. |
| Not in the first version | Editing, deleting, read receipts, typing indicators. Each needs its own ADR. |

## Schema `Smooches.UI/sql/0N-order-messages.sql`

The number is set when it's built, after the scripts that come before it.

```sql
CREATE TABLE dbo.OrderMessages (
    OrderMessagesKey NVARCHAR(64)   NOT NULL CONSTRAINT PK_OrderMessages PRIMARY KEY,
    TodoId           NVARCHAR(64)   NOT NULL,   -- the order (dbo.Todos key)
    AuthorUid        NVARCHAR(64)   NOT NULL,   -- Users.Uid (Entra oid)
    Body             NVARCHAR(500)  NOT NULL,
    CreatedAt        DATETIME2(3)   NOT NULL DEFAULT SYSUTCDATETIME(),
    EditedAt         DATETIME2(3)   NULL,       -- reserved; not used in the first version
    DeletedAt        DATETIME2(3)   NULL        -- reserved; not used in the first version
);
CREATE INDEX IX_OrderMessages_Todo ON dbo.OrderMessages(TodoId, CreatedAt);
```

The first-sign-in relink must also rewrite `OrderMessages.AuthorUid`. Add any foreign key onto
`Users.Uid` with `ON UPDATE CASCADE`, or not at all (F-0001, ADR-0009).

## API

```
GET  /api/todos/{id}/messages        -> [{ id, authorUid, authorName, body, createdAt }]  (oldest first)
POST /api/todos/{id}/messages { body } -> the new message
```

After the database write, the service calls the notifier ([ADR-0008](../docs/decisions/ADR.md)) with
event `OrderMessagePosted` for the other participant:
- **In-app (SignalR):** the thread updates live on both screens; the partner gets an alert if
  **Receive notifications** is on.
- **Push (iOS):** "Sam sent you a message about Back rub".
- **Text (when enabled, ADR-0021):** in full-notification mode, the same words plus the order link; in nudge mode, the shared nudge. **Never the message body**
  ([ADR-0018](../docs/decisions/ADR.md) parity; it keeps the words in the app and off lock screens).

## Web and iOS

A **Messages** section on the order's detail view: the thread, oldest first, and a box to send. Links
from texts and push notifications open this view. The same event contract serves both apps.

## Tests (write first)

- The two participants can read and post; a third user gets 404 for both (negative assertion).
- Empty and over-500-character bodies are refused.
- `OrderMessagePosted` reaches only the other participant.
- The text channel's message for this event never contains the body.
- The relink rewrites `AuthorUid` (extend the existing relink tests).

## Done when

Both partners can talk about an order in the app, the thread updates live, and a text about a message
links straight to it.
