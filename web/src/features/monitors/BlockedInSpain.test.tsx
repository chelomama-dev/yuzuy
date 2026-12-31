import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { App } from '../../App';

describe('Monitor blocked in Spain', () => {
  it('is marked in the list and explained in the detail, and stays up', async () => {
    const user = userEvent.setup();
    render(<App />);
    await user.click(screen.getByRole('button', { name: /Entrar en modo demo/i }));
    await user.click(await screen.findByRole('link', { name: 'Monitores' }));

    const row = (await screen.findByRole('link', { name: 'Auth & Token Health' })).closest('tr')!;
    expect(within(row).getByText('Bloqueado en España')).toBeInTheDocument();
    expect(within(row).getByText('Activo')).toBeInTheDocument();
    expect(screen.getAllByText('Bloqueado en España')).toHaveLength(1);

    await user.click(within(row).getByRole('link'));

    expect(
      await screen.findByRole('heading', { name: 'Bloqueado en España en Movistar, DIGI' }),
    ).toBeInTheDocument();
  });
});
