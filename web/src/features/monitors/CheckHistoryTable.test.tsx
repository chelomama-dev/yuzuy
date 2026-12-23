import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import type { CheckResult } from '../../core/api/types';
import { CheckHistoryTable } from './CheckHistoryTable';

function makeCheck(id: number, errorSummary: string | null = null): CheckResult {
  return {
    checkResultId: id,
    monitorId: 'm-1',
    executedAt: new Date(Date.UTC(2026, 11, 8, 12, 0, 0) - id * 60_000).toISOString(),
    status: errorSummary ? 'down' : 'up',
    httpStatusCode: errorSummary ? 500 : 200,
    dnsMs: 10,
    tcpMs: 20,
    tlsMs: 30,
    ttfbMs: 40,
    totalMs: 100 + id,
    sslDaysRemaining: 60,
    errorSummary,
  };
}

describe('CheckHistoryTable', () => {
  it('shows ten checks per page and moves between pages', async () => {
    const user = userEvent.setup();
    const checks = Array.from({ length: 23 }, (_, i) => makeCheck(i + 1));
    render(<CheckHistoryTable checks={checks} isLoading={false} />);

    expect(screen.getByText(/Historial de comprobaciones \(23\)/)).toBeInTheDocument();
    expect(screen.getAllByRole('row')).toHaveLength(11); // header + 10
    expect(screen.getByText('Página 1 de 3')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Anterior' })).toBeDisabled();

    await user.click(screen.getByRole('button', { name: 'Siguiente' }));
    await user.click(screen.getByRole('button', { name: 'Siguiente' }));

    expect(screen.getByText('Página 3 de 3')).toBeInTheDocument();
    expect(screen.getByText('21–23 de 23')).toBeInTheDocument();
    expect(screen.getAllByRole('row')).toHaveLength(4); // header + 3
    expect(screen.getByRole('button', { name: 'Siguiente' })).toBeDisabled();
  });

  it('hides the pager when everything fits in one page', () => {
    render(<CheckHistoryTable checks={[makeCheck(1)]} isLoading={false} />);
    expect(screen.queryByRole('button', { name: 'Siguiente' })).not.toBeInTheDocument();
  });

  it('shows a green OK badge for passing checks and the error for failing ones', () => {
    render(
      <CheckHistoryTable
        checks={[makeCheck(1), makeCheck(2, 'Status 500 (esperado 200)')]}
        isLoading={false}
      />,
    );
    const [, okRow, failRow] = screen.getAllByRole('row');

    const okBadge = within(okRow).getByText('OK');
    // The inline value: computed styles resolve var(), and the stylesheet isn't loaded here.
    expect(okBadge.style.color).toBe('var(--up-ink)');
    expect(within(failRow).getByText('Status 500 (esperado 200)')).toHaveClass('text-[var(--down-ink)]');
  });
});
