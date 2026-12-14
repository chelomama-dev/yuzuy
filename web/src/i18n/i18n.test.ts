import { createHttpApiClient } from '../core/api/client';
import i18n, { deviceLanguage, setLanguage } from './index';

describe('i18n', () => {
  afterEach(() => vi.restoreAllMocks());

  it.each([
    [['es-ES', 'en'], 'es'],
    [['es-MX'], 'es'],
    [['en-US', 'es'], 'en'],
    [['fr-FR'], 'en'],
  ])('picks %j as %s', (languages, expected) => {
    vi.spyOn(navigator, 'languages', 'get').mockReturnValue(languages);
    expect(deviceLanguage()).toBe(expected);
  });

  it('uses plural forms', async () => {
    await setLanguage('en');
    expect(i18n.t('teams.pendingInvitations', { count: 1 })).toBe('You have 1 pending invitation');
    expect(i18n.t('teams.pendingInvitations', { count: 3 })).toBe('You have 3 pending invitations');
    await setLanguage('es');
    expect(i18n.t('teams.pendingInvitations', { count: 3 })).toBe('Tienes 3 invitaciones pendientes');
  });

  it('sends the UI language to the API in Accept-Language', async () => {
    const fetchMock = vi.fn(async () => new Response('{}', { status: 200 }));
    vi.stubGlobal('fetch', fetchMock);
    await setLanguage('en');

    await createHttpApiClient(async () => null).getMe();

    const init = (fetchMock.mock.calls[0] as unknown as [string, RequestInit])[1];
    expect(new Headers(init.headers).get('Accept-Language')).toBe('en');
    vi.unstubAllGlobals();
  });
});
