import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { vi } from 'vitest';
import { UnsubscribePage } from './UnsubscribePage';

// A plain function, not vi.fn: Vitest reports a vi.fn whose promise rejects as a failure even when the page catches it.
const api = vi.hoisted(() => ({
  calls: [] as string[],
  result: (): Promise<void> => Promise.resolve(),
}));
vi.mock('../../core/api/client', () => ({
  unsubscribeEmailAlerts: (token: string) => {
    api.calls.push(token);
    return api.result();
  },
}));

function renderAt(url: string) {
  render(
    <MemoryRouter initialEntries={[url]}>
      <Routes>
        <Route path="/baja" element={<UnsubscribePage />} />
      </Routes>
    </MemoryRouter>,
  );
}

describe('UnsubscribePage', () => {
  beforeEach(() => {
    api.calls = [];
    api.result = () => Promise.resolve();
  });

  it('only unsubscribes after the click, with the token from the link', async () => {
    const user = userEvent.setup();
    renderAt('/baja?token=abc-123');

    expect(api.calls).toEqual([]);
    await user.click(screen.getByRole('button', { name: 'Dejar de recibir alertas por email' }));

    expect(api.calls).toEqual(['abc-123']);
    expect(await screen.findByRole('status')).toHaveTextContent('ya no recibirás alertas por email');
  });

  it('explains when the API refuses the token', async () => {
    api.result = () => Promise.reject(new Error('HTTP 400'));
    const user = userEvent.setup();
    renderAt('/baja?token=forged');

    await user.click(screen.getByRole('button', { name: 'Dejar de recibir alertas por email' }));

    expect(await screen.findByRole('alert')).toHaveTextContent('No hemos podido darte de baja');
  });

  it('says the link is broken when it has no token', () => {
    renderAt('/baja');

    expect(screen.getByRole('alert')).toHaveTextContent('Este enlace no es válido');
    expect(screen.queryByRole('button')).not.toBeInTheDocument();
  });
});
