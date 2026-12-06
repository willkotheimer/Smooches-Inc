/// <reference types="vite/client" />

interface ImportMetaEnv {
  /** .NET API base, e.g. http://localhost:5221/api */
  readonly VITE_API_BASE_URL: string;
  /** Entra app registration (client) id */
  readonly VITE_ENTRA_CLIENT_ID: string;
  /** https://<tenant-subdomain>.ciamlogin.com/<tenant-id> */
  readonly VITE_ENTRA_AUTHORITY: string;
  /** api://<client-id>/access_as_user */
  readonly VITE_ENTRA_API_SCOPE: string;
}

interface ImportMeta {
  readonly env: ImportMetaEnv;
}
