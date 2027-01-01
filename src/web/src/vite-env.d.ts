/// <reference types="vite/client" />

// Public build-time settings only. Never add secrets (NFR-32).
// The VITE_AUTH_* settings and VITE_IMPRESSUM_URL are required: vite build fails without them (config/requiredEnv.ts).
interface ImportMetaEnv {
  /** Base URL of the API, e.g. https://<function-app>.azurewebsites.net/api. Defaults to /api. */
  readonly VITE_API_BASE_URL?: string;
  /** Sign-in authority, e.g. https://login.microsoftonline.com/<tenant ID>. */
  readonly VITE_AUTH_AUTHORITY: string;
  /** Client ID of the frontend app registration. */
  readonly VITE_AUTH_CLIENT_ID: string;
  /** Scope for the API, e.g. api://<API client ID>/access_as_user. */
  readonly VITE_AUTH_API_SCOPE: string;
  /** Comma-separated extra trusted hosts, only for the local mock issuer. */
  readonly VITE_AUTH_KNOWN_AUTHORITIES?: string;
  /** Link target of "Impressum" in the footer. */
  readonly VITE_IMPRESSUM_URL: string;
}

interface ImportMeta {
  readonly env: ImportMetaEnv;
}
