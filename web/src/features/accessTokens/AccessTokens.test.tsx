import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { App } from '../../App';

describe('Access tokens', () => {
  it('shows a new token once, lists it and revokes it after asking', async () => {
    window.history.pushState({}, '', '/access-tokens');
    const user = userEvent.setup();
    render(<App />);
    await user.click(screen.getByRole('button', { name: /Entrar en modo demo/i }));

    // Opening the page's address directly works: the CLI links to it.
    await user.type(await screen.findByLabelText('Nombre'), 'Portátil');
    await user.selectOptions(screen.getByLabelText('Permiso'), 'Lectura y escritura');
    await user.click(screen.getByRole('button', { name: 'Crear token' }));

    const secret = (await screen.findByText(/^yzy_/)).textContent!;
    expect(await screen.findByText('Tus tokens (2)')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Ya lo he guardado' }));
    expect(screen.queryByText(secret)).not.toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Revocar Portátil' }));
    expect(screen.getByText('Tus tokens (2)')).toBeInTheDocument();
    await user.click(screen.getAllByRole('button', { name: 'Revocar' }).at(-1)!);
    expect(await screen.findByText('Tus tokens (1)')).toBeInTheDocument();
    expect(screen.queryByText('Portátil')).not.toBeInTheDocument();
  });
});
