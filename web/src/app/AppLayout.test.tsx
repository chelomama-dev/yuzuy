import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { AppLayout } from './AppLayout';

vi.mock('../core/auth/AuthContext', () => ({
  useAuth: () => ({ userEmail: 'demo@getyuzuy.com', isDemoMode: true, signOut: vi.fn() }),
}));

function renderLayout() {
  return render(
    <MemoryRouter>
      <AppLayout teams={[]} selectedTeamId="" onSelectTeam={() => {}} openIncidentsCount={0} />
    </MemoryRouter>,
  );
}

describe('AppLayout theme toggle', () => {
  beforeEach(() => {
    localStorage.clear();
    document.documentElement.removeAttribute('data-theme');
    // A dark system theme, whatever the test DOM reports by default.
    vi.stubGlobal('matchMedia', (query: string) => ({ matches: query.includes('dark') }));
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it('follows the system theme until the user picks one', () => {
    renderLayout();

    expect(document.documentElement.hasAttribute('data-theme')).toBe(false);
    expect(localStorage.getItem('yuzuy.theme')).toBeNull();
  });

  it('saves the picked theme and restores it on the next visit', async () => {
    const user = userEvent.setup();
    const { unmount } = renderLayout();

    await user.click(screen.getAllByRole('button', { name: /Claro/i })[0]);

    expect(localStorage.getItem('yuzuy.theme')).toBe('light');
    expect(document.documentElement.getAttribute('data-theme')).toBe('light');

    unmount();
    document.documentElement.removeAttribute('data-theme');
    renderLayout();

    expect(document.documentElement.getAttribute('data-theme')).toBe('light');
    expect(screen.getAllByRole('button', { name: /Oscuro/i }).length).toBeGreaterThan(0);
  });
});
