export interface EntraConfig {
  tenantSubdomain: string;
  tenantId: string;
  clientId: string;
  apiScope: string;
}

export interface AppConfig {
  isDemoMode: boolean;
  apiBaseUrl: string;
  entra: EntraConfig | null;
}

function readEnv(key: string): string {
  const value = import.meta.env[key];
  return typeof value === 'string' ? value.trim() : '';
}

export function loadAppConfig(): AppConfig {
  const isDemoMode = readEnv('VITE_DEMO').toLowerCase() === 'true';
  const apiBaseUrl = readEnv('VITE_API_BASE_URL') || 'https://api.getyuzuy.com';

  const tenantSubdomain = readEnv('VITE_ENTRA_TENANT_SUBDOMAIN') || 'yuzuy';
  const tenantId = readEnv('VITE_ENTRA_TENANT_ID');
  const clientId = readEnv('VITE_ENTRA_CLIENT_ID');
  const apiScope = readEnv('VITE_ENTRA_API_SCOPE');

  const entra =
    tenantId && clientId && apiScope
      ? { tenantSubdomain, tenantId, clientId, apiScope }
      : null;

  return {
    isDemoMode: isDemoMode || (!entra && !readEnv('VITE_API_BASE_URL')),
    apiBaseUrl: apiBaseUrl.replace(/\/+$/, ''),
    entra,
  };
}

export const appConfig = loadAppConfig();
