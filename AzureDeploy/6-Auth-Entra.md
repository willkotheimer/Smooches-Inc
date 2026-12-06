# 6 — Auth: Entra External ID (email sign-in)

[← 5 Deploy & Verify](5-Deploy-and-Verify.md) · [Index](README.md) · Next: [7 — Post-Deploy Data](7-Post-Deploy-Data.md)

> **Required.** Since phase 1 ([NotificationsPlan/1-Entra-Auth.md](../NotificationsPlan/1-Entra-Auth.md))
> the app has no Firebase. Nobody can sign in until this page is done, and the API won't start without
> the `Entra:*` settings.

Smooches uses **Microsoft Entra External ID** with **email sign-in only**: no Google, no other social
providers. The API trusts only the signed access token. It identifies the user by the token's `oid`
claim, and on a user's first sign-in it uses the token's `email` claim to relink their old data.

## Why a dedicated tenant

Don't reuse the Viziwork tenant: Viziwork is live in the App Store.

- **Tenant-wide settings** (branding, email OTP and password rules, MFA, sign-up settings) apply to
  every app in the tenant.
- **The user directory is shared.** Someone with both apps would have one shared account.
- **Reusing it saves almost nothing.** The main saving was Google federation, which Smooches doesn't use.

## Values you'll collect

| Name | Where it comes from | Example |
|---|---|---|
| `TENANT_SUBDOMAIN` | chosen when creating the tenant | `smoochesauth` |
| `TENANT_ID` | tenant **Overview** → Tenant ID | `aaaaaaaa-…` |
| `CLIENT_ID` | app registration **Overview** → Application (client) ID | `bbbbbbbb-…` |

Everything else is derived from those three.

## 1. Create the External ID tenant (~30 min, mostly waiting)

1. Go to [entra.microsoft.com](https://entra.microsoft.com) and choose **Manage tenants → Create**.
   - Pick **External** (not Workforce).
   - Fill in the tenant name, the domain/subdomain (`TENANT_SUBDOMAIN`), the location, and your
     subscription and resource group (for billing; the first 50k monthly active users are free).
2. When provisioning finishes, **switch to the new tenant** (gear icon → Directories). Every step
   below happens inside it.

## 2. App registration

1. Go to **App registrations → New registration**.
   - Name: `Smooches`
   - Supported account types: **Accounts in this organizational directory only**
   - Redirect URI: platform **Single-page application (SPA)**, `http://localhost:3000`
2. Note the **Application (client) ID** (`CLIENT_ID`) and the **Directory (tenant) ID** (`TENANT_ID`).
3. **Expose an API**:
   - Set the Application ID URI to the default `api://<CLIENT_ID>`.
   - **Add a scope** named `access_as_user`, consent by Admins and users, with any display text.
4. **API permissions**:
   - Choose **Add a permission → My APIs → Smooches → `access_as_user`**.
   - Click **Grant admin consent**. *(External ID users can't consent to this themselves. Without this
     step, sign-in works but every API call fails.)*
5. **Token configuration**: choose **Add optional claim → Access → `email`**. Accept the prompt to add
   the Microsoft Graph `email` permission. *(The API relinks old accounts by this claim. Without it,
   provisioning refuses new users with "The access token has no email claim".)*
6. **Manifest**: make sure `"requestedAccessTokenVersion": 2` (it's sometimes shown as
   `accessTokenAcceptedVersion`). Version 1 tokens have a different issuer, and the API rejects them.

## 3. User flow (email only)

1. Go to **External Identities → User flows → New user flow**, named `SignUpSignIn-Smooches`.
   - Identity providers: **Email one-time passcode** (passwordless; recommended) **or** **Email with
     password**. **Don't add Google.**
   - User attributes: **Display Name**.
2. Open the flow and choose **Applications → Add application → Smooches**.

Entra verifies the email address during sign-up. That verification is what makes relink by email safe,
so don't turn it off.

## 4. Run it locally

1. **Database**: apply the phase 1 script to your local database (it's safe to re-run):
   ```bash
   sqlcmd -S localhost -E -C -d Smooches -i Smooches.UI/sql/02-entra-relink.sql
   ```
   The first result set must be **empty**: no two users may share an email.
2. **API**: put these in [`SmoochesApp/appsettings.Development.json`](../SmoochesApp/appsettings.Development.json).
   They're public identifiers, not secrets.
   ```json
   "Entra": {
     "Authority": "https://<TENANT_SUBDOMAIN>.ciamlogin.com/<TENANT_ID>/v2.0",
     "Audience": "api://<CLIENT_ID>"
   }
   ```
3. **SPA**: in `Smooches.UI/.env` (git-ignored; see [`.env.example`](../Smooches.UI/.env.example)),
   delete the old `VITE_API_KEY` … `VITE_MEASUREMENT_ID` Firebase lines and add:
   ```
   VITE_ENTRA_CLIENT_ID=<CLIENT_ID>
   VITE_ENTRA_AUTHORITY=https://<TENANT_SUBDOMAIN>.ciamlogin.com/<TENANT_ID>
   VITE_ENTRA_API_SCOPE=api://<CLIENT_ID>/access_as_user
   ```
4. Start both:
   ```bash
   dotnet run --project SmoochesApp          # http://localhost:5221
   cd Smooches.UI && npm run dev             # http://localhost:3000
   ```

### Test checklist
- [ ] `http://localhost:3000` shows **Sign in**. It takes you to the Entra page (email only, no Google
      button) and brings you back signed in.
- [ ] **Relink:** sign in with an email that matches an existing user in your local database. Your old
      services, orders and reviews appear. In SQL, that user's `Uid` is now a GUID and
      `LegacyFirebaseUid` holds the old Firebase uid.
- [ ] **New user:** sign in with a fresh email in a private window. You get an empty account.
- [ ] **Partner link (by hand until phase 2):** set both emails in
      [`Smooches.UI/sql/manual-link-partners.sql`](../Smooches.UI/sql/manual-link-partners.sql) and run
      it, then refresh both windows. Each now sees the other's offered services and can place an order.
      The Link accounts page shows the link, and says "Not linked yet" for an unlinked account.
- [ ] **Isolation:** a third account sees none of the couple's data.
- [ ] **Sign out** returns you to the sign-in screen.
- [ ] Without a token, `curl http://localhost:5221/api/services` returns **401** and `/api/health`
      returns **200**.

## 5. Deploy (GitHub Actions + Azure)

1. On the app registration, add the production SPA redirect URI `https://<static-web-app-host>`. The
   API's CORS already allows that origin through the `FrontendOrigin` setting.
2. In GitHub, under **Settings → Secrets and variables → Actions → Variables**, add three
   **variables** (they aren't secrets):
   - `ENTRA_TENANT_SUBDOMAIN`
   - `ENTRA_TENANT_ID`
   - `ENTRA_CLIENT_ID`

   [deploy.yml](../.github/workflows/deploy.yml) derives the rest from these: it passes the API's
   `Entra__Authority`/`Entra__Audience` into Bicep and the `VITE_ENTRA_*` values into the SPA build.
3. Apply `Smooches.UI/sql/02-entra-relink.sql` to the Azure SQL database, the same way as `01`
   ([3](3-SQL-Database.md)).

## Gotchas

- **`endpoints_resolution_error` in the browser:** use the **tenant-scoped** authority
  `…ciamlogin.com/<TENANT_ID>`. Don't use the bare subdomain.
- **Signed in, but every API call returns 401:**
  - Admin consent wasn't granted (step 2.4).
  - Or the audience doesn't match: the API accepts both `api://<CLIENT_ID>` and the bare `<CLIENT_ID>`.
  - Or it's a version 1 token (step 2.6).
- **"The access token has no email claim":** add the optional `email` claim to the **access** token
  (step 2.5), then sign out and back in.
- **Relink didn't happen** (empty account despite matching email):
  - Two old users share that email. The API refuses to guess and logs a warning. Merge them by hand,
    then delete the new empty user.
  - Or the email in the database differs from the sign-in email.
