# 1 — Entra-only auth + server-side identity

[Index](README.md) · Next: [2 — Partner invite codes](2-Partner-Invite-Codes.md)

Replace Firebase Google sign-in with **Microsoft Entra External ID, email only**. The API stops trusting
client-sent `uid`s. This phase replaced the old Google-based auth doc with
[AzureDeploy/6-Auth-Entra.md](../AzureDeploy/6-Auth-Entra.md), the step-by-step setup and test runbook.

Reference implementation: Household:
- `HouseHoldApp/Startup.cs` (JWT bearer setup)
- `Services/CurrentUserAccessor.cs`
- `HouseholdApp.ui/src/auth/msalConfig.ts`
- `AzurePipelineSetup/5,6,8,9-*.md`

## 0. React 17 → 18 upgrade (first commit of this phase)

MSAL React and the toast library both expect React 18, so do this first, as its own commit:
- Bump `react`, `react-dom`, `@types/react` and `@types/react-dom` to 18.
- Switch [index.tsx](../Smooches.UI/src/index.tsx) to `createRoot`.
- **Remove `@material-ui/core` v4** from `package.json`. It only supports React 16/17, and nothing in
  `src/` imports it anymore. Remove `prop-types` too if nothing uses it.
- Check `react-router-dom` v5 (it works on 18) and `formik`.
- Run `npm run test:run` and click through every page.

## 1. Entra setup (portal, one-time)

**Use a new, dedicated External ID tenant**, not Viziwork's. Viziwork is live in the App Store, so
nothing done for Smooches should be able to affect it:
- **Tenant-wide settings are shared.** Company branding, the email OTP and password policy, custom URL
  domain, conditional access/MFA and sign-up settings apply to every app in a tenant. Adjusting one of
  them for Smooches would also change Viziwork's sign-in.
- **The user directory is shared.** Someone with both apps would have a single account with the same
  `oid`. If Viziwork's "Delete account" ever starts deleting the Entra user too (today it only deletes
  the database row), it would also delete that person's Smooches sign-in, and the reverse.
- **There's little setup to save.** Reusing the tenant mainly saved redoing the Google federation, and
  Smooches is email-only.

Create the tenant: `entra.microsoft.com` → **Manage tenants → Create → External**. Provisioning can take
about 30 minutes. The first 50k monthly active users are free.

1. In the new tenant, go to **User flows → New user flow** `SignUpSignIn-Smooches`.
   - Identity providers: **Email one-time passcode** (or Email with password). **Do not add Google.**
   - Attributes to collect: Display Name. Return in the token: Email Addresses, Display Name.
2. **App registration** `Smooches`:
   - Platform **SPA**: `http://localhost:5173`, `http://localhost:3000`, `https://<swa-host>`.
   - Platform **Mobile and desktop** (for RN later): `smooches://auth`, plus the Expo Go proxy URI.
   - **Expose an API**: `api://<client-id>`, scope `access_as_user`.
   - **Token configuration**: add optional claim `email` to the access token.
3. Attach the app to the `SignUpSignIn-Smooches` user flow.

External ID verifies the address during sign-up (OTP / verification code). **This verification is
what makes relink by email safe**, so keep it on.

## 2. API

**Package:** `Microsoft.AspNetCore.Authentication.JwtBearer`.

**[Program.cs](../SmoochesApp/Program.cs):**
```csharp
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.Authority = builder.Configuration["Entra:Authority"];          // https://<sub>.ciamlogin.com/<tenantId>/v2.0
        o.TokenValidationParameters.ValidAudiences =
            new[] { builder.Configuration["Entra:Audience"], $"api://{builder.Configuration["Entra:Audience"]}" };
        o.MapInboundClaims = false;                                       // keep "oid", "email" as-is
        // Phase 3 adds OnMessageReceived here for the SignalR access_token query string.
    });
builder.Services.AddAuthorization(o =>
    o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
...
app.UseCors(CorsPolicy);
app.UseAuthentication();
app.UseAuthorization();
```
- The fallback policy means every endpoint requires auth by default. Mark `HealthController` with
  `[AllowAnonymous]`.
- `Entra__Authority` and `Entra__Audience` are already app settings in
  [infra/main.bicep](../infra/main.bicep), so no infra change is needed.

**New: `Services/CurrentUser.cs`.** It's a scoped `ICurrentUser` that reads the `oid` claim from
`HttpContext.User` and exposes `Uid` (the oid), `Email` and `Name`. This is the **only** place the API
learns who is calling.

**Users.Uid becomes the Entra oid.** Every table already joins on `Uid` (string), so no foreign-key
changes are needed. The relink just rewrites the old Firebase uid to the oid.

**Drop client-supplied identity from every controller.** As built, the existing routes stay and
the server scopes them. That's just as safe, with far less client churn. `IAccessScope` = the caller
plus their **confirmed** partner.

| Endpoint | As built |
|---|---|
| `GET /api/users` (was everyone, with emails) | **Removed**, along with the "pick a user" dropdown and user create/edit/delete. Sign-in provisions users. |
| `GET /api/me`, `GET /api/me/link`, `POST /api/me/provision` | New. Who am I, my partner link, and find-or-create/relink. |
| `GET /api/services` / `todos` / `reviews` (no `uid`) | Only yours and your partner's, never everyone's. |
| `…?uid=X` | Only if X is you or your partner. Anyone else's gets an empty list. |
| Body `uid` / `requesterId` on create | Ignored. The server sets them (a todo goes from you to your partner, and only for their **active** services). |
| `PATCH/DELETE /{id}` | Only your own rows (for todos, either participant). Otherwise **404**. Identity fields were removed from the PATCH DTOs. |
| `/api/userjoins` | Only links you're part of. **No create endpoint:** until phase 2, couples are linked by hand with `sql/manual-link-partners.sql`. Only the invitee can confirm a pending link. Either person can unlink. |

Put the ownership checks in the **services**, not the controllers, so they get unit-tested the same way
`ServiceServiceTests` and `ToDoServiceTests` already are.

## 3. Provisioning + relink by email

New endpoint **`POST /api/me/provision`**. The client calls it once after each sign-in, and it's safe to
call repeatedly:

1. A `Users` row with `Uid == oid` exists → update `Name` and `LastSignInTime`, then return it.
2. Otherwise, look for a **legacy** row: `Email` matches the token email (case-insensitive) **and**
   `LegacyFirebaseUid IS NULL` **and** `Uid` is not shaped like an Entra oid (not a GUID). If one is
   found, **relink** inside a single transaction:
   ```sql
   UPDATE Services  SET Uid = @oid          WHERE Uid = @old;
   UPDATE Todos     SET Uid = @oid          WHERE Uid = @old;
   UPDATE Todos     SET RequesterId = @oid  WHERE RequesterId = @old;
   UPDATE Reviews   SET Uid = @oid          WHERE Uid = @old;
   UPDATE UserJoins SET User1FBKey = @oid   WHERE User1FBKey = @old;   -- or Partnerships after phase 2
   UPDATE UserJoins SET User2FBKey = @oid   WHERE User2FBKey = @old;
   UPDATE Users     SET Uid = @oid, LegacyFirebaseUid = @old, RelinkedAt = SYSUTCDATETIME() WHERE UsersKey = @key;
   ```
3. Otherwise → insert a new `Users` row.

Notes:
- If your partner hasn't signed in yet, their rows still hold their Firebase uid. Their own first sign-in
  rewrites them, so the order in which a couple migrates doesn't matter.
- **Duplicate emails:** if more than one legacy row matches, refuse the relink, log it, and create a new
  user. Run a duplicate-email check query **before** cutover (see SQL below).
- Put the relink in `Services/UserProvisioningService.cs` with tests for each branch: existing, relink,
  new, duplicate-email refusal, and "a GUID-shaped Uid never relinks".

**Schema script `Smooches.UI/sql/02-entra-relink.sql`:**
```sql
ALTER TABLE dbo.Users ADD LegacyFirebaseUid NVARCHAR(64) NULL, RelinkedAt DATETIME2(3) NULL;
CREATE UNIQUE INDEX UX_Users_Uid ON dbo.Users(Uid);
CREATE INDEX IX_Users_Email ON dbo.Users(Email);
-- Pre-cutover check: must return 0 rows
SELECT LOWER(Email), COUNT(*) FROM dbo.Users GROUP BY LOWER(Email) HAVING COUNT(*) > 1;
```

## 4. Web (Smooches.UI)

- Add `@azure/msal-browser` and `@azure/msal-react`. **Remove** `firebase`, `re-base`, and the files
  `helpers/apiKeys.ts`, `helpers/data/connection.ts`, `Components/Auth.tsx` and `Sign-in-with-Google.png`.
- New `src/auth/msalConfig.ts`: a copy of Household's version with `VITE_ENTRA_CLIENT_ID`,
  `VITE_ENTRA_AUTHORITY` and `VITE_ENTRA_API_SCOPE`.
- [useAPIRequest.ts](../Smooches.UI/src/data/useAPIRequest.ts) and
  [apiClient.ts](../Smooches.UI/src/helpers/data/apiClient.ts): call `acquireTokenSilent(tokenRequest)`
  and add `Authorization: Bearer …`. If that fails with `InteractionRequiredAuthError`, fall back to
  `acquireTokenRedirect`. Both files get one shared `getAccessToken()`.
- [App/index.tsx](../Smooches.UI/src/App/index.tsx): replace `onAuthStateChanged` with `<MsalProvider>`
  plus a `useIsAuthenticated()` gate. After sign-in, call `/me/provision`, then load the partner.
- [AppContext.tsx](../Smooches.UI/src/context/AppContext.tsx): change `user: firebase.User` to
  `user: Me | null`, where `Me` is what `/me/provision` returns. Rename `getUid` in
  [authData.ts](../Smooches.UI/src/helpers/data/authData.ts) to `getCurrentUserId()`, reading from
  context.
- Sign-in screen: one **"Sign in"** button that runs `loginRedirect(loginRequest)`. The hosted Entra page
  handles email, OTP and sign-up.
- Update the React Query hooks to the new `/mine`, `/partner`, `/assigned` and `/requested` routes in
  [apiRoutes.ts](../Smooches.UI/src/data/apiRoutes.ts).

## 5. Tests, Bruno, CI

- `SmoochesWebAppFactory`: register a **test auth scheme**, used only in the `Testing` environment, that
  sets an `oid` from a request header. This lets the integration tests act as user A and user B and
  confirm A can't read B's todos.
- Bruno: add a `token` env var and an `Authorization: Bearer {{token}}` header. Document how to get a
  token: copy it from the browser's MSAL cache, or use a device-code helper script.
- [deploy.yml](../.github/workflows/deploy.yml): pass `VITE_ENTRA_*` into the SPA build. Remove the
  `VITE_API_KEY` / Firebase vars.

## Done when

- Signing in with email works locally and in Azure, and there's no Google button.
- Every endpoint except `/health` returns 401 without a token.
- An existing user who signs in for the first time sees all their old services, orders and reviews (the
  relink worked).
- The `firebase` package is gone from `package.json`.
