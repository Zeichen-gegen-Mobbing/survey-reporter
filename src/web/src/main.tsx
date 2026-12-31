import '@fontsource/red-hat-display/400.css';
import '@fontsource/red-hat-display/500.css';
import '@fontsource/red-hat-display/700.css';
import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { App } from './App';
import { readAuthConfig } from './auth/config';
import { createMsalAuth, createMsalClient } from './auth/msalAuth';

// Public sign-in settings only (NFR-32), set at build time.
const config = readAuthConfig({
  VITE_AUTH_AUTHORITY: import.meta.env.VITE_AUTH_AUTHORITY,
  VITE_AUTH_CLIENT_ID: import.meta.env.VITE_AUTH_CLIENT_ID,
  VITE_AUTH_API_SCOPE: import.meta.env.VITE_AUTH_API_SCOPE,
  VITE_AUTH_KNOWN_AUTHORITIES: import.meta.env.VITE_AUTH_KNOWN_AUTHORITIES,
});
const auth = createMsalAuth(createMsalClient(config), config.apiScope);

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <App auth={auth} />
  </StrictMode>,
);
