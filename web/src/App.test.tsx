import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { App } from './App';

describe('Yuzuy Web App (demo mode)', () => {
  it('signs in, filters monitors, opens detail with latency/SSL, and runs check-now', async () => {
    const user = userEvent.setup();
    render(<App />);

    expect(screen.getByRole('heading', { name: 'Yuzuy Web' })).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: /Entrar en modo demo/i }));

    expect(await screen.findByRole('heading', { name: 'Core Platform' })).toBeInTheDocument();
    expect(await screen.findByText('Auth & Token Health')).toBeInTheDocument();
    expect(screen.getByText('Stripe Webhook Receiver')).toBeInTheDocument();

    // Filter by status = down
    await user.selectOptions(screen.getByLabelText('Filtrar por estado'), 'down');
    expect(screen.queryByText('Auth & Token Health')).not.toBeInTheDocument();
    expect(screen.getByText('Stripe Webhook Receiver')).toBeInTheDocument();

    // Reset filter and open monitor detail
    await user.selectOptions(screen.getByLabelText('Filtrar por estado'), 'all');
    await user.click(screen.getByRole('link', { name: 'Auth & Token Health' }));

    expect(
      await screen.findByRole('heading', { name: 'Auth & Token Health' }),
    ).toBeInTheDocument();
    expect(screen.getByText(/Desglose de latencia/i)).toBeInTheDocument();
    expect(screen.getByText(/Certificado SSL\/TLS/i)).toBeInTheDocument();
    expect(screen.getByText(/Historial de comprobaciones \(3\)/i)).toBeInTheDocument();

    // Run manual check-now and verify check count increments
    await user.click(screen.getByRole('button', { name: /Comprobar ahora/i }));
    expect(await screen.findByText(/Historial de comprobaciones \(4\)/i)).toBeInTheDocument();
  });
});
