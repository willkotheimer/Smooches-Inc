import { createRoot } from 'react-dom/client';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { MsalProvider } from '@azure/msal-react';
import { EventType, type AuthenticationResult } from '@azure/msal-browser';
import '@fortawesome/fontawesome-free/css/all.min.css';
import './styles/tailwind.css';
import App from './App';
import reportWebVitals from './reportWebVitals';
import { isAuthConfigured, msalInstance } from './auth/msalConfig';

const queryClient = new QueryClient();
const root = createRoot(document.getElementById('root')!);

// After a sign-in redirect, make the returned account the active one.
// (Registering the callback before initialize() is allowed; it fires later.)
msalInstance.addEventCallback((event) => {
  if (event.eventType === EventType.LOGIN_SUCCESS) {
    const payload = event.payload as AuthenticationResult | null;
    if (payload?.account) msalInstance.setActiveAccount(payload.account);
  }
});

if (!isAuthConfigured) {
  // A build without VITE_ENTRA_* can't sign anyone in. Say so instead of failing mysteriously.
  root.render(
    <div style={{ padding: 24, fontFamily: 'sans-serif' }}>
      <h1>Sign-in isn&apos;t configured</h1>
      <p>
        Set VITE_ENTRA_CLIENT_ID, VITE_ENTRA_AUTHORITY and VITE_ENTRA_API_SCOPE (see
        Smooches.UI/.env.example and AzureDeploy/6-Auth-Entra.md), then restart.
      </p>
    </div>,
  );
} else {
  // Every other MSAL call must run after initialize().
  msalInstance.initialize().then(() => {
    const accounts = msalInstance.getAllAccounts();
    if (!msalInstance.getActiveAccount() && accounts.length > 0) {
      msalInstance.setActiveAccount(accounts[0]);
    }

    root.render(
      <MsalProvider instance={msalInstance}>
        <QueryClientProvider client={queryClient}>
          <App />
        </QueryClientProvider>
      </MsalProvider>,
    );
  });
}

// If you want to start measuring performance in your app, pass a function
// to log results (for example: reportWebVitals(console.log))
// or send to an analytics endpoint. Learn more: https://bit.ly/CRA-vitals
reportWebVitals();
