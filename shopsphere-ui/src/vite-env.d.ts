/// <reference types="vite/client" />

// Tells TypeScript which values exist in the .env file.
interface ImportMetaEnv {
  readonly VITE_API_BASE_URL: string;
  readonly VITE_RABBITMQ_DASHBOARD_URL?: string;
}

interface ImportMeta {
  readonly env: ImportMetaEnv;
}
