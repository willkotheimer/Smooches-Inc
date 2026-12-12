import { createContext, useContext } from 'react';
import type { User, UserJoin } from '../types';

/**
 * Global, app-wide user/partner state, consumed via useAppContext().
 *
 * `user` is three-state: null = still signing in / loading, false = signed out,
 * User = the signed-in, provisioned account (from POST /api/me/provision).
 */
export interface AppContextValue {
  user: User | false | null;
  /** The signed-in user's uid (Entra oid). Empty until signed in. */
  userKey: string;
  /** The linked partner's uid (pending or confirmed). Empty when unlinked. */
  otherKey: string;
  /** The partner's display name, or '' when unlinked. */
  partnerName: string;
  /** The partner link itself (pending or confirmed), or null. */
  joinedUser: UserJoin | null;
}

export const defaultAppContext: AppContextValue = {
  user: null,
  userKey: '',
  otherKey: '',
  partnerName: '',
  joinedUser: null,
};

export const AppContext = createContext<AppContextValue>(defaultAppContext);

export const useAppContext = (): AppContextValue => useContext(AppContext);
