import { useEffect, useRef } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import type { ApiClient } from './api/client';
import type { MeResponse, UpdateMeRequest } from './api/types';
import { currentLanguage, setLanguage } from '../i18n';

/** The browser's IANA time zone, or null when it can't tell. */
export function browserTimeZone(): string | null {
  try {
    return Intl.DateTimeFormat().resolvedOptions().timeZone || null;
  } catch {
    return null;
  }
}

/**
 * Keeps the UI and the profile in step (ADR 0010): a language the user already chose wins over this
 * device's, and a profile without a language or time zone gets this device's, once per session.
 */
export function useProfileSync(me: MeResponse | undefined, apiClient: ApiClient) {
  const queryClient = useQueryClient();
  const sentFor = useRef<string | null>(null);

  useEffect(() => {
    if (!me) return;

    if (me.language && me.language !== currentLanguage()) {
      void setLanguage(me.language);
    }

    // At most one PATCH per user and session, even if it fails: the profile can still be fixed in Settings.
    if (sentFor.current === me.userId) return;
    const patch: UpdateMeRequest = {};
    if (me.language === null) patch.language = currentLanguage();
    const timeZone = browserTimeZone();
    if (!me.timeZoneChosen && timeZone) patch.timeZone = timeZone;
    if (Object.keys(patch).length === 0) return;

    sentFor.current = me.userId;
    apiClient
      .updateMe(patch)
      .then((updated) => queryClient.setQueryData(['me'], updated))
      .catch(() => {
        // A time zone the server doesn't know is rejected; the default (UTC) stays until chosen.
      });
  }, [me, apiClient, queryClient]);
}
