import { renderHook, waitFor } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import type { ReactNode } from 'react';
import type { ApiClient } from './api/client';
import type { MeResponse } from './api/types';
import { browserTimeZone, useProfileSync } from './profileSync';
import i18n from '../i18n';

const baseMe: MeResponse = {
  userId: 'user-1',
  displayName: 'Ada',
  email: 'ada@example.com',
  language: 'es',
  timeZone: 'Europe/Madrid',
  timeZoneChosen: true,
  quietHoursStart: null,
  quietHoursEnd: null,
  emailAlertsEnabled: true,
  teams: [],
  invitations: [],
};

function setup(me: MeResponse) {
  const updateMe = vi.fn(async (patch: object) => ({ ...me, ...patch }));
  const apiClient = { updateMe } as unknown as ApiClient;
  const queryClient = new QueryClient();
  const wrapper = ({ children }: { children: ReactNode }) => (
    <QueryClientProvider client={queryClient}>{children}</QueryClientProvider>
  );
  renderHook(() => useProfileSync(me, apiClient), { wrapper });
  return { updateMe, queryClient };
}

describe('useProfileSync', () => {
  it('sends this device language and time zone once when the profile has none', async () => {
    const { updateMe, queryClient } = setup({
      ...baseMe,
      language: null,
      timeZone: 'UTC',
      timeZoneChosen: false,
    });

    await waitFor(() => expect(updateMe).toHaveBeenCalledTimes(1));
    expect(updateMe).toHaveBeenCalledWith({ language: 'es', timeZone: browserTimeZone() });
    await waitFor(() => expect(queryClient.getQueryData<MeResponse>(['me'])?.language).toBe('es'));
  });

  it('applies the profile language over this device one and sends nothing when all is set', async () => {
    const { updateMe } = setup({ ...baseMe, language: 'en' });

    await waitFor(() => expect(i18n.language).toBe('en'));
    expect(updateMe).not.toHaveBeenCalled();
  });

  it('keeps a chosen UTC time zone', async () => {
    const { updateMe } = setup({ ...baseMe, timeZone: 'UTC', timeZoneChosen: true });

    await new Promise((resolve) => setTimeout(resolve, 0));
    expect(updateMe).not.toHaveBeenCalled();
  });
});
