import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { App } from '../../App';

async function openChannels() {
  window.history.pushState({}, '', '/alert-channels');
  const user = userEvent.setup();
  render(<App />);
  await user.click(screen.getByRole('button', { name: /Entrar en modo demo/i }));
  return user;
}

describe('Alert channels', () => {
  it('adds a webhook, shows its secret once, tests it and deletes it after asking', async () => {
    const user = await openChannels();

    await user.selectOptions(await screen.findByLabelText('Enviar a'), 'Webhook');
    await user.type(screen.getByLabelText('Nombre'), 'Mi servidor');
    await user.type(screen.getByLabelText('URL del webhook'), 'https://example.com/hook?key=secreta');
    await user.click(screen.getByRole('button', { name: 'Añadir canal' }));

    const secret = (await screen.findByText(/^whsec_/)).textContent!;
    expect(await screen.findByText('Canales (2)')).toBeInTheDocument();
    expect(screen.queryByText(/secreta/)).not.toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Ya lo he guardado' }));
    expect(screen.queryByText(secret)).not.toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Probar Mi servidor' }));
    expect(await screen.findByText('Prueba enviada a «Mi servidor».')).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Borrar Mi servidor' }));
    expect(screen.getByText('Canales (2)')).toBeInTheDocument();
    await user.click(screen.getAllByRole('button', { name: 'Borrar' }).at(-1)!);
    expect(await screen.findByText('Canales (1)')).toBeInTheDocument();
  });

  it('lets members look but not change anything', async () => {
    const user = await openChannels();
    await user.selectOptions(await screen.findByLabelText('Equipo activo'), '22222222-2222-2222-2222-222222222222');

    expect(await screen.findByText(/Solo los administradores/)).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Añadir canal' })).not.toBeInTheDocument();
  });
});
