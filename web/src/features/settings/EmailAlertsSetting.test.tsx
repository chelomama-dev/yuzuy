import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { App } from '../../App';

describe('Email alerts setting', () => {
  it('is on by default and can be turned off', async () => {
    const user = userEvent.setup();
    render(<App />);
    await user.click(screen.getByRole('button', { name: /Entrar en modo demo/i }));
    await user.click(await screen.findByRole('link', { name: 'Ajustes' }));

    const toggle = await screen.findByRole('checkbox', { name: 'Recibir alertas por email' });
    expect(toggle).toBeChecked();

    await user.click(toggle);
    await user.click(screen.getByRole('button', { name: 'Guardar preferencias' }));
    expect(await screen.findByText('Preferencias guardadas.')).toBeInTheDocument();

    await user.click(screen.getByRole('link', { name: 'Monitores' }));
    await user.click(screen.getByRole('link', { name: 'Ajustes' }));
    expect(await screen.findByRole('checkbox', { name: 'Recibir alertas por email' })).not.toBeChecked();
  });
});
