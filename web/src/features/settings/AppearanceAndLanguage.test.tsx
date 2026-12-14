import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { App } from '../../App';
import { reloadThemePreference } from '../../core/theme';
import i18n from '../../i18n';

async function openSettings() {
  const user = userEvent.setup();
  render(<App />);
  await user.click(screen.getByRole('button', { name: /Entrar en modo demo/i }));
  await user.click(await screen.findByRole('link', { name: 'Ajustes' }));
  return user;
}

describe('Settings: appearance and language', () => {
  beforeEach(() => {
    localStorage.clear();
    reloadThemePreference();
  });

  it('switches the whole UI to English, remembers it and saves it to the profile', async () => {
    const user = await openSettings();

    await user.selectOptions(await screen.findByRole('combobox', { name: 'Idioma' }), 'en');

    expect(await screen.findByRole('heading', { name: 'Settings' })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Monitors' })).toBeInTheDocument();
    expect(i18n.language).toBe('en');
    expect(localStorage.getItem('yuzuy.language')).toBe('en');
    expect(document.documentElement.lang).toBe('en');

    // The profile now says English: coming back keeps it.
    await user.click(screen.getByRole('link', { name: 'Monitors' }));
    await user.click(screen.getByRole('link', { name: 'Settings' }));
    const select = await screen.findByRole('combobox', { name: 'Language' });
    expect(select).toHaveValue('en');

    // And back, so the shared demo profile is Spanish again for the other tests.
    await user.selectOptions(select, 'es');
    expect(await screen.findByRole('heading', { name: 'Ajustes' })).toBeInTheDocument();
    expect(localStorage.getItem('yuzuy.language')).toBe('es');
  });

  it('offers System, Light and Dark, and System forgets the stored choice', async () => {
    const user = await openSettings();
    const themes = await screen.findByRole('radiogroup', { name: 'Tema' });

    expect(within(themes).getByRole('radio', { name: 'Sistema' })).toHaveAttribute('aria-checked', 'true');

    await user.click(within(themes).getByRole('radio', { name: 'Oscuro' }));
    expect(localStorage.getItem('yuzuy.theme')).toBe('dark');
    expect(document.documentElement.getAttribute('data-theme')).toBe('dark');
    expect(within(themes).getByRole('radio', { name: 'Oscuro' })).toHaveAttribute('aria-checked', 'true');

    await user.click(within(themes).getByRole('radio', { name: 'Sistema' }));
    expect(localStorage.getItem('yuzuy.theme')).toBeNull();
    expect(document.documentElement.hasAttribute('data-theme')).toBe(false);
  });
});
