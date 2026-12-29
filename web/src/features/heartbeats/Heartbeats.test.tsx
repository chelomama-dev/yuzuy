import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { App } from '../../App';

async function openHeartbeats() {
  window.history.pushState({}, '', '/');
  const user = userEvent.setup();
  render(<App />);
  await user.click(screen.getByRole('button', { name: /Entrar en modo demo/i }));
  await user.click(await screen.findByRole('link', { name: 'Heartbeats' }));
  return user;
}

describe('Heartbeats', () => {
  it('creates one, shows how to connect the job, renews its URL, pauses and deletes it', async () => {
    const user = await openHeartbeats();
    await user.click(screen.getByRole('link', { name: 'Nuevo heartbeat' }));
    await user.type(screen.getByLabelText('Nombre'), 'Informe semanal');
    await user.clear(screen.getByRole('spinbutton', { name: 'Periodo' }));
    await user.type(screen.getByRole('spinbutton', { name: 'Periodo' }), '7');
    await user.click(screen.getByRole('button', { name: 'Crear heartbeat' }));

    expect(await screen.findByRole('heading', { name: 'Informe semanal' })).toBeInTheDocument();
    expect(screen.getByRole('status')).toHaveTextContent('Esperando el primer aviso');
    expect(screen.getByText('7 días')).toBeInTheDocument();
    const url = screen.getByText(/\/hb\/demo-token-\d+$/).textContent;
    expect(screen.getByText(/^if \.\/job\.sh; then curl/)).toHaveTextContent(`${url}/fail`);

    await user.click(screen.getByRole('button', { name: 'Renovar URL' }));
    // The old URL dies at once, so it asks first.
    expect(screen.getByText(url!)).toBeInTheDocument();
    await user.click(screen.getAllByRole('button', { name: 'Renovar URL' })[1]);
    await vi.waitFor(() => expect(screen.queryByText(url!)).not.toBeInTheDocument());

    await user.click(screen.getByRole('button', { name: 'Pausar' }));
    expect(await screen.findByText('Pausado')).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Eliminar heartbeat' }));
    await user.click(screen.getAllByRole('button', { name: 'Eliminar heartbeat' })[1]);
    expect(await screen.findByRole('link', { name: 'Backup nocturno' })).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Informe semanal' })).not.toBeInTheDocument();
  });

  it('links a heartbeat incident to its heartbeat, without a response diff', async () => {
    const user = await openHeartbeats();
    await user.click(screen.getByRole('link', { name: /Incidentes/ }));
    await user.click(await screen.findByRole('link', { name: /Sincronización de facturas/ }));

    const link = await screen.findByRole('link', { name: 'Ver heartbeat' });
    expect(screen.queryByText('Última respuesta OK')).not.toBeInTheDocument();
    await user.click(link);

    expect(await screen.findByRole('heading', { name: 'Sincronización de facturas' })).toBeInTheDocument();
  });
});
