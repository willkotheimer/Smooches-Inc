import { InteractionRequiredAuthError } from '@azure/msal-browser';
import { loginRequest, msalInstance, tokenRequest } from './msalConfig';

/**
 * An access token for the Smooches API, for the signed-in account.
 * Silent (cached or refreshed) in the normal case. If Entra needs the user to interact
 * again (session expired, consent changed), redirect to sign-in and stop this call.
 */
export async function getAccessToken(): Promise<string> {
  const account = msalInstance.getActiveAccount() ?? msalInstance.getAllAccounts()[0];
  if (!account) throw new Error('Not signed in');

  try {
    const result = await msalInstance.acquireTokenSilent({ ...tokenRequest, account });
    return result.accessToken;
  } catch (error) {
    if (error instanceof InteractionRequiredAuthError) {
      await msalInstance.acquireTokenRedirect({ ...tokenRequest, account });
    }
    throw error;
  }
}

/** Authorization header for API calls. */
export async function authHeader(): Promise<Record<string, string>> {
  return { Authorization: `Bearer ${await getAccessToken()}` };
}

export const signIn = () => msalInstance.loginRedirect(loginRequest);

export const signOut = () =>
  msalInstance.logoutRedirect({ postLogoutRedirectUri: window.location.origin });
