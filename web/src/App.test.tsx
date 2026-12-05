import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { App } from './App';

describe('Yuzuy Web App (demo mode)', () => {
  it('signs in with demo mode and renders team dashboard monitors', async () => {
    const user = userEvent.setup();
    render(<App />);

    expect(screen.getByRole('heading', { name: 'Yuzuy Web' })).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: /Entrar en modo demo/i }));

    expect(await screen.findByRole('heading', { name: 'Core Platform' })).toBeInTheDocument();
    expect(await screen.findByText('Auth & Token Health')).toBeInTheDocument();
    expect(screen.getByText('Stripe Webhook Receiver')).toBeInTheDocument();
  });
});
