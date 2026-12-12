# 2 — Partner handshake (invite codes)

[← 1 Entra auth](1-Entra-Auth.md) · [Index](README.md) · Next: [3 — SignalR notifications](3-SignalR-Notifications.md)

Replace `UserJoins` with Viziwork's **capability invite code** handshake. Phase 1 already removed the
"browse every user" picker, so until this phase ships, couples are linked by hand
(`sql/manual-link-partners.sql`).

**No email infrastructure needed.** As in Household, the code is shown on screen and shared however
the inviter likes: copy, the phone's share sheet, or a text. Nothing is sent by the server. Emailing
the code is an optional later add-on (Azure Communication Services Email), not a prerequisite. Household has a household (many members). Smooches has a **couple**: each user has at most
one partner.

Reference implementation: Household:
- `DataAccess/MembershipService.cs` (`CreateInviteCode`, `RedeemInviteCode`, `NewUniqueCode`)
- `Models/Membership.cs`
- `Tests/DataAccess/MembershipInviteCodeTests.cs`

## The flow

1. **Alex** opens *Link partner* and taps **"Get a code"**. The API creates a pending partnership and
   returns a code like `K7QM-3XRP`. Alex shares it any way they like (text, out loud).
2. **Sam** opens *Link partner*, enters the code, and sees: **"Join Alex as your partner?"**
   (`GET /api/partnerships/code/{code}` previews the inviter's name without using up the code).
3. Sam taps **Confirm**. The partnership becomes `Accepted` and the code is used up.
4. In phase 3, Alex gets a live `PartnerLinked` notification and their screen updates on its own.

The code is the capability: anyone holding a live code can link with its creator. That's why codes are
**single-use, expire after 48 hours, are 8 characters from a 31-letter alphabet** (about 8.5×10¹¹
possible codes), and are **rate-limited** on redeem.

## Schema `Smooches.UI/sql/03-partnerships.sql`

```sql
CREATE TABLE dbo.Partnerships (
    PartnershipsKey NVARCHAR(64)  NOT NULL CONSTRAINT PK_Partnerships PRIMARY KEY,
    InviterUid      NVARCHAR(64)  NOT NULL,          -- Users.Uid (Entra oid)
    InviteeUid      NVARCHAR(64)  NULL,              -- null until the code is redeemed
    Status          TINYINT       NOT NULL,          -- 0 Pending, 1 Accepted, 2 Cancelled, 3 Ended
    InviteCode      NVARCHAR(16)  NULL,              -- cleared when it leaves Pending
    CodeExpiresAt   DATETIME2(3)  NULL,
    AcceptedAt      DATETIME2(3)  NULL,
    EndedAt         DATETIME2(3)  NULL,
    CreatedAt       DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt       DATETIME2(3)  NOT NULL DEFAULT SYSUTCDATETIME()
);
CREATE UNIQUE INDEX UX_Partnerships_LiveCode ON dbo.Partnerships(InviteCode) WHERE InviteCode IS NOT NULL;
CREATE INDEX IX_Partnerships_Inviter ON dbo.Partnerships(InviterUid, Status);
CREATE INDEX IX_Partnerships_Invitee ON dbo.Partnerships(InviteeUid, Status);

-- Carry over confirmed legacy links as Accepted partnerships.
INSERT dbo.Partnerships (PartnershipsKey, InviterUid, InviteeUid, Status, AcceptedAt, CreatedAt, UpdatedAt)
SELECT UserJoinsKey, User1FBKey, User2FBKey, 1, UpdatedAt, CreatedAt, UpdatedAt
FROM dbo.UserJoins WHERE Confirm = 1 AND User1FBKey IS NOT NULL AND User2FBKey IS NOT NULL;
-- Keep dbo.UserJoins for one release as a rollback path, then drop it.
```

Phase 1's relink must also rewrite `Partnerships.InviterUid` and `InviteeUid`. Add those two `UPDATE`s
to `UserProvisioningService` in this PR.

## Rules (in `Services/PartnershipService.cs`, unit-tested)

| Action | Rule |
|---|---|
| Create code | The caller must have **no Accepted partnership**. Any earlier Pending code from the caller is **Cancelled** (one live code per person). |
| Preview code | Returns the inviter's display name only. Unknown, expired and used codes all return the same 404: "That code is not valid." |
| Redeem code | The code is Pending and not expired. **The caller isn't the inviter.** **Neither** person already has an Accepted partner. Then set `InviteeUid`, mark it Accepted, clear the code, and cancel any Pending code the redeemer had made. |
| Unlink | Either partner can unlink: the row is marked `Ended` (kept for history). Orders and reviews stay. The partner's services are no longer visible. |
| Partner lookup | `GET /api/partner` returns the other person's `{ uid, name }` (never their email) from the caller's single Accepted row, or 204. |

Code generation: copy `NewUniqueCode()` from Household (`RandomNumberGenerator`, alphabet
`ABCDEFGHJKMNPQRSTUVWXYZ23456789`). Display it as `XXXX-XXXX`. On input, uppercase it and strip spaces
and dashes.

**Rate limiting:** use `AddRateLimiter` with a fixed window on `POST /api/partnerships/redeem`, for
example 10 tries per user per 10 minutes. This is what keeps brute-forcing codes impractical.

## Endpoints

```
POST   /api/partnerships/code          -> { code, expiresAt }
GET    /api/partnerships/code/{code}   -> { inviterName }            (preview)
POST   /api/partnerships/redeem        { code } -> { partner }
DELETE /api/partnerships/current       -> 204                        (unlink)
GET    /api/partner                    -> { uid, name } | 204
GET    /api/partnerships/pending       -> my live code, if any (so "Get a code" can show it again)
```

Delete `UserJoinsController`, `UserJoinService`, `UserJoinRepository`, `UserJoinHelper` and their tests
once the web client no longer calls them.

## Web

- [UserJoin.tsx](../Smooches.UI/src/Components/UserJoin.tsx),
  [UserRequest.tsx](../Smooches.UI/src/Components/Forms/UserRequest.tsx) and
  [LinkUserCard.tsx](../Smooches.UI/src/Components/Cards/LinkUserCard.tsx) are replaced by
  `PartnerLinkPage` with two cards:
  - **Invite**: a "Get a code" button, the code in large type, a copy button, an expiry countdown, and
    "Cancel code".
  - **Have a code?**: the input, then a preview ("Join Alex?"), then Confirm.
  - When linked: "You and Sam are partners 💕" with an Unlink action behind a confirmation dialog.
- [App/index.tsx](../Smooches.UI/src/App/index.tsx): replace `getJoinedUser` and the
  `otherName[0][1].name` digging with `usePartner()` → `{ uid, name }`. Simplify `AppContext` to
  `{ me, partner }`, which drops `userKey`, `otherKey`, `otherName`, `joinedUser` and `joinedUserName`.
- Pages that need a partner (Request, Reviews) show a friendly "Link your partner first" empty state.

## Done when

- Two accounts can link with a code. Expired, reused, self-redeemed and already-partnered cases each
  show a clear message.
- No endpoint lists all users.
- Couples who were already linked are still linked after the migration.
