import { createContext, useContext, useEffect, useMemo, useState, type ReactNode } from 'react';
import { PublicClientApplication, type AccountInfo } from '@azure/msal-browser';
import { appConfig } from '../config';
import { createDemoApiClient, createHttpApiClient, type ApiClient } from '../api/client';

export interface AuthContextValue {
  isAuthenticated: boolean;
  isLoading: boolean;
  isDemoMode: boolean;
  userEmail: string | null;
  error: string | null;
  apiClient: ApiClient;
  signIn: () => Promise<void>;
  signOut: () => Promise<void>;
}

const AuthContext = createContext<AuthContextValue | null>(null);

function buildMsalInstance(): PublicClientApplication | null {
  if (appConfig.isDemoMode || !appConfig.entra) {
    return null;
  }

  const { tenantSubdomain, tenantId, clientId } = appConfig.entra;
  const authority = `https://${tenantSubdomain}.ciamlogin.com/${tenantId}`;

  return new PublicClientApplication({
    auth: {
      clientId,
      authority,
      knownAuthorities: [`${tenantSubdomain}.ciamlogin.com`],
      redirectUri: `${window.location.origin}/auth/callback`,
      postLogoutRedirectUri: window.location.origin,
    },
    cache: {
      cacheLocation: 'sessionStorage',
    },
  });
}

export function AuthProvider({ children }: { children: ReactNode }) {
  const [msal] = useState<PublicClientApplication | null>(() => buildMsalInstance());
  const [account, setAccount] = useState<AccountInfo | null>(null);
  const [demoSignedIn, setDemoSignedIn] = useState<boolean>(false);
  const [isLoading, setIsLoading] = useState<boolean>(!appConfig.isDemoMode && Boolean(msal));
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!msal) return;

    let cancelled = false;
    (async () => {
      try {
        await msal.initialize();
        const redirectResult = await msal.handleRedirectPromise();
        const activeAccount = redirectResult?.account ?? msal.getAllAccounts()[0] ?? null;
        if (!cancelled) {
          if (activeAccount) {
            msal.setActiveAccount(activeAccount);
          }
          setAccount(activeAccount);
        }
      } catch (err) {
        if (!cancelled) {
          setError(err instanceof Error ? err.message : 'Error al iniciar sesión.');
        }
      } finally {
        if (!cancelled) {
          setIsLoading(false);
        }
      }
    })();

    return () => {
      cancelled = true;
    };
  }, [msal]);

  const apiClient = useMemo<ApiClient>(() => {
    if (appConfig.isDemoMode || !msal || !appConfig.entra) {
      return createDemoApiClient();
    }

    const scopes = [appConfig.entra.apiScope];
    return createHttpApiClient(async () => {
      const active = msal.getActiveAccount() ?? msal.getAllAccounts()[0];
      if (!active) return null;
      const result = await msal.acquireTokenSilent({ account: active, scopes });
      return result.accessToken;
    });
  }, [msal]);

  const value = useMemo<AuthContextValue>(
    () => ({
      isAuthenticated: appConfig.isDemoMode ? demoSignedIn : Boolean(account),
      isLoading,
      isDemoMode: appConfig.isDemoMode,
      userEmail: appConfig.isDemoMode
        ? demoSignedIn
          ? 'demo@getyuzuy.com'
          : null
        : account?.username ?? null,
      error,
      apiClient,
      async signIn() {
        setError(null);
        if (appConfig.isDemoMode) {
          setDemoSignedIn(true);
          return;
        }
        if (!msal || !appConfig.entra) {
          setError('Entra External ID no está configurado en este entorno.');
          return;
        }
        await msal.loginRedirect({
          scopes: ['openid', 'profile', 'email', appConfig.entra.apiScope],
        });
      },
      async signOut() {
        if (appConfig.isDemoMode) {
          setDemoSignedIn(false);
          return;
        }
        if (msal) {
          await msal.logoutRedirect();
        }
      },
    }),
    [account, apiClient, demoSignedIn, error, isLoading, msal],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext);
  if (!ctx) {
    throw new Error('useAuth debe usarse dentro de AuthProvider.');
  }
  return ctx;
}
