import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { App } from './App';

// A brand-new user: the demo client with no teams and no invitations.
vi.mock('./core/api/client', async (importOriginal) => {
  const actual = await importOriginal<typeof import('./core/api/client')>();
  return {
    ...actual,
    createDemoApiClient: () => {
      const client = actual.createDemoApiClient();
      void client.deleteMe();
      return client;
    },
  };
});

describe('Yuzuy Web App (first sign-in without a team)', () => {
  it('asks for a team before showing team-scoped pages', async () => {
    const user = userEvent.setup();
    render(<App />);

    await user.click(screen.getByRole('button', { name: /Entrar en modo demo/i }));

    expect(
      await screen.findByRole('heading', { name: 'Crea tu primer equipo' }),
    ).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: /Nuevo monitor/i })).not.toBeInTheDocument();
    expect(screen.getByText('Aún no tienes equipo')).toBeInTheDocument();

    // Monitors are team-scoped too.
    await user.click(screen.getByRole('link', { name: 'Monitores' }));
    expect(screen.getByRole('heading', { name: 'Crea tu primer equipo' })).toBeInTheDocument();

    await user.type(screen.getByLabelText('Nombre del equipo'), 'Mi equipo');
    await user.click(screen.getByRole('button', { name: 'Crear equipo' }));

    expect(await screen.findByRole('link', { name: /Nuevo monitor/i })).toBeInTheDocument();
    expect(screen.queryByRole('heading', { name: 'Crea tu primer equipo' })).not.toBeInTheDocument();
    expect(screen.getByLabelText('Equipo activo')).toHaveDisplayValue('Mi equipo');
  });
});
