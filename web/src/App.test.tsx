import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { App } from './App';

describe('Yuzuy Web App (demo mode)', () => {
  it('completes full workflow across Dashboard, Monitors, Incidents, Teams, and Settings', async () => {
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

    // Create a new monitor using cURL importer
    await user.click(screen.getByRole('link', { name: 'Monitores' }));
    await user.click(screen.getByRole('link', { name: /Nuevo monitor/i }));
    await user.type(
      screen.getByLabelText('Comando cURL'),
      'curl -X POST https://api.example.dev/v2/ping -H "X-Test: 1"',
    );
    await user.click(screen.getByRole('button', { name: 'Importar cURL' }));
    await user.click(screen.getByRole('button', { name: 'Crear monitor' }));
    expect(
      await screen.findByRole('heading', { name: 'POST api.example.dev/v2/ping' }),
    ).toBeInTheDocument();

    // Open Incidents, view side-by-side diff, and acknowledge
    await user.click(screen.getByRole('link', { name: /Incidentes/i }));
    await user.click(await screen.findByRole('link', { name: /Stripe Webhook Receiver/i }));
    expect(await screen.findByText('Última respuesta OK')).toBeInTheDocument();
    expect(screen.getByText('Respuesta fallida')).toBeInTheDocument();
    expect(screen.getByText(/UPSTREAM_TIMEOUT/)).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: /Reconocer incidente/i }));
    expect(await screen.findByText(/Reconocido por/i)).toBeInTheDocument();

    // Teams: invite member, create project, accept pending invitation
    await user.click(screen.getByRole('link', { name: 'Equipos' }));
    expect(await screen.findByText(/Invitaciones pendientes para ti/i)).toBeInTheDocument();
    await user.type(screen.getByLabelText('Nombre del nuevo proyecto'), 'Staging');
    await user.click(screen.getByRole('button', { name: 'Añadir proyecto' }));
    expect(await screen.findByText('Staging')).toBeInTheDocument();

    await user.type(screen.getByLabelText('Email para invitar'), 'nuevo@getyuzuy.com');
    await user.click(screen.getByRole('button', { name: 'Enviar invitación' }));
    expect(await screen.findByText('nuevo@getyuzuy.com')).toBeInTheDocument();

    // Settings: update timezone and save
    await user.click(screen.getByRole('link', { name: 'Ajustes' }));
    await user.selectOptions(screen.getByLabelText('Zona horaria'), 'UTC');
    await user.click(screen.getByRole('button', { name: 'Guardar preferencias' }));
    expect(await screen.findByText('Preferencias guardadas.')).toBeInTheDocument();
  });
});
