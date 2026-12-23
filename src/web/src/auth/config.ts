export interface AuthConfig {
  /** e.g. https://login.microsoftonline.com/<tenant ID> */
  authority: string;
  /** Client ID of the frontend app registration. */
  clientId: string;
  /** e.g. api://<API client ID>/access_as_user */
  apiScope: string;
  /** Extra trusted hosts, only for the local mock issuer. Empty for Entra ID. */
  knownAuthorities: string[];
}

export interface AuthEnv {
  VITE_AUTH_AUTHORITY?: string;
  VITE_AUTH_CLIENT_ID?: string;
  VITE_AUTH_API_SCOPE?: string;
  VITE_AUTH_KNOWN_AUTHORITIES?: string;
}

/**
 * Reads the public sign-in settings (no secrets, NFR-32). Returns null if one is missing,
 * so the app can say that sign-in isn't set up instead of failing later.
 */
export function readAuthConfig(env: AuthEnv): AuthConfig | null {
  const authority = env.VITE_AUTH_AUTHORITY?.trim();
  const clientId = env.VITE_AUTH_CLIENT_ID?.trim();
  const apiScope = env.VITE_AUTH_API_SCOPE?.trim();
  if (!authority || !clientId || !apiScope) {
    return null;
  }
  const knownAuthorities = (env.VITE_AUTH_KNOWN_AUTHORITIES ?? '')
    .split(',')
    .map((host) => host.trim())
    .filter(Boolean);
  return { authority, clientId, apiScope, knownAuthorities };
}
