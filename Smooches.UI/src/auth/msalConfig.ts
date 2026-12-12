import { PublicClientApplication, type Configuration } from '@azure/msal-browser';

// Microsoft Entra External ID (email sign-in only, no social providers). Values come from
// VITE_ENTRA_* so the same build works against dev/prod tenants. They are public
// identifiers, not secrets: they ship in the bundle.
const clientId = import.meta.env.VITE_ENTRA_CLIENT_ID;
const authority = import.meta.env.VITE_ENTRA_AUTHORITY; // https://<sub>.ciamlogin.com/<tenantId>

// MSAL only trusts well-known Microsoft hosts by default; ciamlogin.com must be listed.
const knownAuthorities = authority ? [new URL(authority).host] : [];

export const msalConfig: Configuration = {
  auth: {
    clientId,
    authority,
    knownAuthorities,
    // Redirect flow returns to the app origin, where MsalProvider processes the
    // response. Must match a SPA redirect URI on the app registration.
    redirectUri: window.location.origin,
    postLogoutRedirectUri: window.location.origin,
  },
  cache: {
    cacheLocation: 'localStorage', // stay signed in across tabs and restarts
  },
};

/** The API's delegated scope, e.g. api://<client-id>/access_as_user. */
export const apiScope = import.meta.env.VITE_ENTRA_API_SCOPE;

// Ask for the API scope at sign-in so its access token (and consent) is cached up front.
export const loginRequest = { scopes: ['openid', 'profile', 'email', apiScope] };
export const tokenRequest = { scopes: [apiScope] };

/** True when the build has the Entra settings it needs; the sign-in screen explains if not. */
export const isAuthConfigured = Boolean(clientId && authority && apiScope);

// One shared instance for <MsalProvider> and the API layer.
export const msalInstance = new PublicClientApplication(msalConfig);
