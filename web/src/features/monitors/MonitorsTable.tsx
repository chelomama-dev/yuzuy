import { useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { Play, Search } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import type { MonitorStatus, MonitorSummary, ProjectSummary } from '../../core/api/types';
import { formatInterval, monitorStatusMeta } from '../../core/formatters';

interface MonitorsTableProps {
  monitors: MonitorSummary[];
  projects: ProjectSummary[];
  isLoading: boolean;
  checkingMonitorId: string | null;
  checkError: string | null;
  onCheckNow: (monitorId: string) => void;
}

export function MonitorsTable({
  monitors,
  projects,
  isLoading,
  checkingMonitorId,
  checkError,
  onCheckNow,
}: MonitorsTableProps) {
  const { t } = useTranslation();
  const [search, setSearch] = useState('');
  const [statusFilter, setStatusFilter] = useState<'all' | MonitorStatus>('all');
  const [projectFilter, setProjectFilter] = useState<string>('all');

  const projectNames = useMemo(
    () => new Map(projects.map((p) => [p.projectId, p.name])),
    [projects],
  );

  const filtered = useMemo(() => {
    const query = search.trim().toLowerCase();
    return monitors.filter((m) => {
      if (statusFilter !== 'all' && m.status !== statusFilter) return false;
      if (projectFilter !== 'all' && (m.projectId ?? '') !== projectFilter) return false;
      if (query && !m.name.toLowerCase().includes(query) && !m.url.toLowerCase().includes(query)) {
        return false;
      }
      return true;
    });
  }, [monitors, projectFilter, search, statusFilter]);

  return (
    <section className="rounded-xl border border-[var(--border)] bg-[var(--surface)] overflow-hidden">
      <div className="px-5 py-4 border-b border-[var(--border)] flex flex-col md:flex-row md:items-center gap-3 justify-between">
        <h2 className="font-semibold text-sm">
          {filtered.length !== monitors.length
            ? t('monitors.countFiltered', { shown: filtered.length, total: monitors.length })
            : t('monitors.count', { total: monitors.length })}
        </h2>

        <div className="flex flex-wrap items-center gap-2">
          <div className="relative">
            <Search className="h-3.5 w-3.5 text-[var(--ink-subtle)] absolute left-3 top-1/2 -translate-y-1/2" />
            <input
              type="search"
              value={search}
              onChange={(e) => setSearch(e.target.value)}
              placeholder={t('monitors.searchPlaceholder')}
              aria-label={t('monitors.search')}
              className="rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] pl-8 pr-3 py-1.5 text-xs text-[var(--ink)] placeholder:text-[var(--ink-subtle)] focus:outline-none focus:border-[var(--yuzu)]"
            />
          </div>

          <select
            aria-label={t('monitors.filterByProject')}
            value={projectFilter}
            onChange={(e) => setProjectFilter(e.target.value)}
            className="rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] px-2.5 py-1.5 text-xs text-[var(--ink)] focus:outline-none focus:border-[var(--yuzu)]"
          >
            <option value="all">{t('monitors.allProjects')}</option>
            {projects.map((p) => (
              <option key={p.projectId} value={p.projectId}>
                {p.name}
              </option>
            ))}
          </select>

          <select
            aria-label={t('monitors.filterByStatus')}
            value={statusFilter}
            onChange={(e) => setStatusFilter(e.target.value as 'all' | MonitorStatus)}
            className="rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] px-2.5 py-1.5 text-xs text-[var(--ink)] focus:outline-none focus:border-[var(--yuzu)]"
          >
            {(['all', 'pending', 'up', 'degraded', 'down', 'paused'] as const).map((status) => (
              <option key={status} value={status}>
                {t(`statusFilter.${status}`)}
              </option>
            ))}
          </select>
        </div>
      </div>

      {checkError && (
        <div
          role="alert"
          className="mx-5 mt-4 rounded-lg border border-[var(--down)] bg-[var(--down-bg)] text-[var(--down-ink)] px-3.5 py-2 text-xs"
        >
          {checkError}
        </div>
      )}

      {isLoading ? (
        <div className="p-6 text-sm text-[var(--ink-muted)]">{t('monitors.loading')}</div>
      ) : filtered.length === 0 ? (
        <div className="p-6 text-sm text-[var(--ink-muted)]">
          {t('monitors.noneMatch')}
        </div>
      ) : (
        <div className="overflow-x-auto">
          <table className="w-full text-left text-sm">
            <thead className="border-b border-[var(--border)] text-xs uppercase tracking-wider text-[var(--ink-subtle)]">
              <tr>
                <th className="px-5 py-3 font-medium">{t('monitors.columns.status')}</th>
                <th className="px-5 py-3 font-medium">{t('monitors.columns.monitor')}</th>
                <th className="px-5 py-3 font-medium">{t('monitors.columns.endpoint')}</th>
                <th className="px-5 py-3 font-medium">{t('monitors.columns.uptime24h')}</th>
                <th className="px-5 py-3 font-medium">{t('monitors.columns.latency')}</th>
                <th className="px-5 py-3 font-medium">{t('monitors.columns.ssl')}</th>
                <th className="px-5 py-3 font-medium text-right">{t('monitors.columns.action')}</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-[var(--border)]">
              {filtered.map((monitor) => {
                const meta = monitorStatusMeta[monitor.status];
                const projectName = monitor.projectId
                  ? projectNames.get(monitor.projectId)
                  : undefined;
                const sslWarning =
                  monitor.sslDaysRemaining != null && monitor.sslDaysRemaining <= 14;
                const isChecking = checkingMonitorId === monitor.monitorId;

                return (
                  <tr
                    key={monitor.monitorId}
                    className="hover:bg-[var(--surface-raised)] transition-colors"
                  >
                    <td className="px-5 py-3.5">
                      <span
                        className="inline-flex items-center gap-1.5 px-2.5 py-0.5 rounded-full text-xs font-medium"
                        style={{ backgroundColor: meta.bg, color: meta.ink }}
                      >
                        <span
                          className="h-1.5 w-1.5 rounded-full"
                          style={{ backgroundColor: meta.dot }}
                        />
                        {t(`status.${monitor.status}`)}
                      </span>
                      {monitor.blockedInSpainBy != null && monitor.blockedInSpainBy.length > 0 && (
                        <span
                          className="mt-1 block w-fit px-2.5 py-0.5 rounded-full text-xs whitespace-nowrap bg-[var(--degraded-bg)] text-[var(--degraded-ink)]"
                          title={monitor.blockedInSpainBy.join(', ')}
                        >
                          {t('monitors.blockedInSpain')}
                        </span>
                      )}
                    </td>
                    <td className="px-5 py-3.5">
                      <Link
                        to={`/monitors/${monitor.monitorId}`}
                        className="font-medium text-[var(--ink)] hover:text-[var(--yuzu-ink)] underline-offset-2 hover:underline"
                      >
                        {monitor.name}
                      </Link>
                      <div className="text-xs text-[var(--ink-subtle)] flex items-center gap-2 mt-0.5">
                        {projectName && <span>{projectName}</span>}
                        <span>· {t('monitors.every', { interval: formatInterval(monitor.intervalSeconds) })}</span>
                      </div>
                    </td>
                    <td className="px-5 py-3.5 font-mono text-xs text-[var(--ink-muted)] max-w-xs truncate">
                      <span className="font-semibold text-[var(--ink)] mr-1.5">
                        {monitor.httpMethod}
                      </span>
                      {monitor.url}
                    </td>
                    <td className="px-5 py-3.5 font-mono text-xs">
                      {monitor.uptime24hPercent != null
                        ? `${monitor.uptime24hPercent.toFixed(2)} %`
                        : '—'}
                    </td>
                    <td className="px-5 py-3.5 font-mono text-xs">
                      {monitor.lastTotalMs != null ? `${monitor.lastTotalMs} ms` : '—'}
                    </td>
                    <td
                      className="px-5 py-3.5 font-mono text-xs"
                      style={sslWarning ? { color: 'var(--degraded-ink)' } : undefined}
                    >
                      {monitor.sslDaysRemaining != null ? `${monitor.sslDaysRemaining} d` : '—'}
                    </td>
                    <td className="px-5 py-3.5 text-right">
                      <button
                        type="button"
                        disabled={isChecking}
                        onClick={() => onCheckNow(monitor.monitorId)}
                        className="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-lg border border-[var(--border)] bg-[var(--surface-raised)] hover:border-[var(--yuzu)] text-xs text-[var(--ink)] disabled:opacity-50 cursor-pointer"
                      >
                        <Play className="h-3 w-3" />
                        {isChecking ? t('monitors.checking') : t('monitors.check')}
                      </button>
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      )}
    </section>
  );
}
