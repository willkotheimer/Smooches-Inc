import { useEffect, useState } from 'react';
import { BrowserRouter as Router } from 'react-router-dom';
import { InteractionStatus } from '@azure/msal-browser';
import { useIsAuthenticated, useMsal } from '@azure/msal-react';
import { useQuery } from '@tanstack/react-query';
import Navbar from '../Components/Navbar';
import Routes from '../helpers/routes';
import { apiRequest } from '../helpers/data/apiClient';
import { AppContext, type AppContextValue } from '../context/AppContext';
import type { LinkView, User } from '../types';

export default function App() {
  const { accounts, inProgress } = useMsal();
  const isAuthenticated = useIsAuthenticated();
  const account = accounts[0];
  const [me, setMe] = useState<User | null>(null);
  const [provisionError, setProvisionError] = useState('');

  // Find-or-create (and on first Entra sign-in, relink) the caller's account. Runs once
  // per signed-in account, including on page refresh. Identity comes from the token;
  // the name is only a display fallback from the ID token.
  useEffect(() => {
    if (!account) {
      setMe(null);
      return;
    }
    setProvisionError('');
    apiRequest<User>('/me/provision', 'POST', { name: account.name ?? null })
      .then(setMe)
      .catch((error: Error) => {
        console.error('Provisioning failed', error);
        setProvisionError(error.message);
      });
  }, [account?.homeAccountId]); // eslint-disable-line react-hooks/exhaustive-deps

  // The partner link (pending or confirmed). Invalidated by the link/confirm/reject mutations.
  const { data: link } = useQuery<LinkView>(['link'], () => apiRequest<LinkView>('/me/link'), {
    enabled: Boolean(me),
  });

  const signingIn = inProgress !== InteractionStatus.None || (isAuthenticated && !me && !provisionError);

  const contextValue: AppContextValue = {
    user: me ?? (signingIn ? null : false),
    userKey: me?.uid ?? '',
    otherKey: link?.partner?.uid ?? '',
    partnerName: link?.partner?.name ?? '',
    joinedUser: link?.join ?? null,
  };

  return (
    <AppContext.Provider value={contextValue}>
      <div className="App">
        <Router>
          <Navbar />
          {provisionError ? (
            <div className="mx-auto max-w-xl p-6 text-center text-sm">
              <p className="font-bold">We couldn&apos;t set up your account.</p>
              <p className="mt-2 break-words text-muted">{provisionError}</p>
            </div>
          ) : (
            <Routes />
          )}
        </Router>
      </div>
    </AppContext.Provider>
  );
}
