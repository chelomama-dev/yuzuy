import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import type { CheckResult } from '../../core/api/types';
import { formatLocalDateTime, monitorStatusMeta } from '../../core/formatters';

const CHECKS_PER_PAGE = 10;

export function CheckHistoryTable({ checks, isLoading }: { checks: CheckResult[]; isLoading: boolean }) {
  const { t } = useTranslation();
  const [page, setPage] = useState(0);
  const pageCount = Math.max(1, Math.ceil(checks.length / CHECKS_PER_PAGE));
  // New checks arrive at the top; clamp so a shrinking list never strands us on an empty page.
  const currentPage = Math.min(page, pageCount - 1);
  const firstIndex = currentPage * CHECKS_PER_PAGE;
  const pageChecks = checks.slice(firstIndex, firstIndex + CHECKS_PER_PAGE);

  return (
    <section className="rounded-xl border border-[var(--border)] bg-[var(--surface)] overflow-hidden">
      <div className="px-5 py-4 border-b border-[var(--border)]">
        <h2 className="font-semibold text-sm">{t('checks.title', { count: checks.length })}</h2>
      </div>

      {isLoading ? (
        <div className="p-6 text-sm text-[var(--ink-muted)]">{t('checks.loading')}</div>
      ) : checks.length === 0 ? (
        <div className="p-6 text-sm text-[var(--ink-muted)]">
          {t('checks.empty')}
        </div>
      ) : (
        <div className="overflow-x-auto">
          <table className="w-full text-left text-xs">
            <thead className="border-b border-[var(--border)] uppercase tracking-wider text-[var(--ink-subtle)]">
              <tr>
                <th className="px-4 py-3 font-medium">{t('checks.columns.date')}</th>
                <th className="px-4 py-3 font-medium">{t('monitors.columns.status')}</th>
                <th className="px-4 py-3 font-medium">HTTP</th>
                <th className="px-4 py-3 font-medium">DNS</th>
                <th className="px-4 py-3 font-medium">TCP</th>
                <th className="px-4 py-3 font-medium">TLS</th>
                <th className="px-4 py-3 font-medium">TTFB</th>
                <th className="px-4 py-3 font-medium">Total</th>
                <th className="px-4 py-3 font-medium">{t('checks.columns.detail')}</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-[var(--border)] font-mono">
              {pageChecks.map((c) => {
                const meta = monitorStatusMeta[c.status];
                return (
                  <tr key={c.checkResultId} className="hover:bg-[var(--surface-raised)]">
                    <td className="px-4 py-2.5 text-[var(--ink-muted)] whitespace-nowrap">
                      {formatLocalDateTime(c.executedAt)}
                    </td>
                    <td className="px-4 py-2.5">
                      <span
                        className="inline-flex items-center px-2 py-0.5 rounded-full font-sans font-medium"
                        style={{ backgroundColor: meta.bg, color: meta.ink }}
                      >
                        {t(`status.${c.status}`)}
                      </span>
                    </td>
                    <td className="px-4 py-2.5">{c.httpStatusCode ?? '—'}</td>
                    <td className="px-4 py-2.5 text-[var(--ink-muted)]">
                      {c.dnsMs != null ? `${c.dnsMs} ms` : '—'}
                    </td>
                    <td className="px-4 py-2.5 text-[var(--ink-muted)]">
                      {c.tcpMs != null ? `${c.tcpMs} ms` : '—'}
                    </td>
                    <td className="px-4 py-2.5 text-[var(--ink-muted)]">
                      {c.tlsMs != null ? `${c.tlsMs} ms` : '—'}
                    </td>
                    <td className="px-4 py-2.5 text-[var(--ink-muted)]">
                      {c.ttfbMs != null ? `${c.ttfbMs} ms` : '—'}
                    </td>
                    <td className="px-4 py-2.5 font-semibold">
                      {c.totalMs != null ? `${c.totalMs} ms` : '—'}
                    </td>
                    <td className="px-4 py-2.5 font-sans max-w-xs truncate">
                      {c.errorSummary ? (
                        <span className="text-[var(--down-ink)]" title={c.errorSummary}>
                          {c.errorSummary}
                        </span>
                      ) : (
                        <span
                          className="inline-flex items-center px-2 py-0.5 rounded-full font-medium"
                          style={{ backgroundColor: 'var(--up-bg)', color: 'var(--up-ink)' }}
                        >
                          OK
                        </span>
                      )}
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      )}

      {pageCount > 1 && (
        <div className="flex items-center justify-between gap-2 px-5 py-3 border-t border-[var(--border)] text-xs text-[var(--ink-muted)]">
          <span>
            {t('pagination.range', {
              from: firstIndex + 1,
              to: firstIndex + pageChecks.length,
              total: checks.length,
            })}
          </span>
          <div className="flex items-center gap-2">
            <button
              type="button"
              onClick={() => setPage(currentPage - 1)}
              disabled={currentPage === 0}
              className="px-2.5 py-1 rounded-md border border-[var(--border)] cursor-pointer hover:bg-[var(--surface-raised)] disabled:opacity-40 disabled:cursor-not-allowed"
            >
              {t('pagination.previous')}
            </button>
            <span className="font-mono">
              {t('pagination.page', { page: currentPage + 1, count: pageCount })}
            </span>
            <button
              type="button"
              onClick={() => setPage(currentPage + 1)}
              disabled={currentPage >= pageCount - 1}
              className="px-2.5 py-1 rounded-md border border-[var(--border)] cursor-pointer hover:bg-[var(--surface-raised)] disabled:opacity-40 disabled:cursor-not-allowed"
            >
              {t('pagination.next')}
            </button>
          </div>
        </div>
      )}
    </section>
  );
}
