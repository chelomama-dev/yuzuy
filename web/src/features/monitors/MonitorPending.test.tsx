import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { App } from '../../App';

describe('Pending monitor', () => {
  it('shows a new monitor as pending, not active, until its first check', async () => {
    const user = userEvent.setup();
    render(<App />);
    await user.click(screen.getByRole('button', { name: /Entrar en modo demo/i }));
    await user.click(await screen.findByRole('link', { name: 'Monitores' }));
    await user.click(screen.getByRole('link', { name: /Nuevo monitor/i }));
    await user.type(screen.getByLabelText('Comando cURL'), 'curl https://www.example.dev/');
    await user.click(screen.getByRole('button', { name: 'Importar cURL' }));
    await user.click(screen.getByRole('button', { name: 'Crear monitor' }));

    expect(await screen.findByRole('heading', { name: /GET www\.example\.dev/ })).toBeInTheDocument();
    expect(screen.getByText('Pendiente')).toBeInTheDocument();
    expect(screen.queryByText('Activo')).not.toBeInTheDocument();
    expect(screen.getByRole('status')).toHaveTextContent('Esperando la primera comprobación');

    await user.click(screen.getByRole('button', { name: /Comprobar ahora/i }));

    expect(await screen.findByText(/Historial de comprobaciones \(1\)/i)).toBeInTheDocument();
    expect(screen.queryByText('Pendiente')).not.toBeInTheDocument();
  });
});
