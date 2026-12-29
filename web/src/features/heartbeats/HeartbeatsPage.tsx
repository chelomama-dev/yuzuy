import { Link } from 'react-router-dom';
import { Plus } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import type { HeartbeatSummary, ProjectSummary } from '../../core/api/types';
import { formatLocalDateTime } from '../../core/formatters';
import { StatusPill } from './StatusPill';
import { useFormatDuration } from './useFormatDuration';

interface HeartbeatsPageProps {
  teamName: string;
  heartbeats: HeartbeatSummary[];
  projects: ProjectSummary[];
  isLoading: boolean;
  isError: boolean;
}

export function HeartbeatsPage({ teamName, heartbeats, projects, isLoading, isError }: HeartbeatsPageProps) {
  const { t } = useTranslation();
  const formatDuration = useFormatDuration();
  const projectNames = new Map(projects.map((p) => [p.projectId, p.name]));

  return (
    <div className="space-y-6">
      <header className="flex flex-col sm:flex-row sm:items-end justify-between gap-3">
        <div>
          <p className="text-xs uppercase tracking-wider text-[var(--ink-subtle)]">{teamName}</p>
          <h1 className="text-2xl font-bold tracking-tight mt-1">{t('nav.heartbeats')}</h1>
          <p className="text-sm text-[var(--ink-muted)] mt-1 max-w-2xl">{t('heartbeats.intro')}</p>
        </div>
        <Link
          to="/heartbeats/new"
          className="inline-flex items-center gap-1.5 rounded-xl bg-[var(--yuzu)] hover:bg-[var(--yuzu-hover)] text-[var(--on-yuzu)] font-semibold px-4 py-2 text-sm transition-colors self-start sm:self-auto shrink-0"
        >
          <Plus className="h-4 w-4" />
          {t('heartbeats.new')}
        </Link>
      </header>

      <section className="rounded-xl border border-[var(--border)] bg-[var(--surface)] overflow-hidden">
        {isLoading ? (
          <div className="p-6 text-sm text-[var(--ink-muted)]">{t('heartbeats.loading')}</div>
        ) : isError ? (
          <div role="alert" className="p-6 text-sm text-[var(--down-ink)]">
            {t('heartbeats.listFailed')}
          </div>
        ) : heartbeats.length === 0 ? (
          <div className="p-6 text-sm text-[var(--ink-muted)]">{t('heartbeats.empty')}</div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm">
              <thead className="border-b border-[var(--border)] text-xs uppercase tracking-wider text-[var(--ink-subtle)]">
                <tr>
                  <th className="px-5 py-3 font-medium">{t('monitors.columns.status')}</th>
                  <th className="px-5 py-3 font-medium">{t('heartbeats.job')}</th>
                  <th className="px-5 py-3 font-medium">{t('heartbeats.period')}</th>
                  <th className="px-5 py-3 font-medium">{t('heartbeats.lastPing')}</th>
                  <th className="px-5 py-3 font-medium">{t('heartbeats.nextDue')}</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-[var(--border)]">
                {heartbeats.map((h) => (
                  <tr key={h.monitorId} className="hover:bg-[var(--surface-raised)] transition-colors">
                    <td className="px-5 py-3.5">
                      <StatusPill status={h.status} />
                    </td>
                    <td className="px-5 py-3.5">
                      <Link
                        to={`/heartbeats/${h.monitorId}`}
                        className="font-medium text-[var(--ink)] hover:text-[var(--yuzu-ink)] underline-offset-2 hover:underline"
                      >
                        {h.name}
                      </Link>
                      {h.projectId && (
                        <div className="text-xs text-[var(--ink-subtle)] mt-0.5">{projectNames.get(h.projectId)}</div>
                      )}
                    </td>
                    <td className="px-5 py-3.5 text-xs whitespace-nowrap">{formatDuration(h.periodSeconds)}</td>
                    <td className="px-5 py-3.5 font-mono text-xs whitespace-nowrap">{formatLocalDateTime(h.lastPingAt)}</td>
                    <td className="px-5 py-3.5 font-mono text-xs whitespace-nowrap">{formatLocalDateTime(h.nextPingDueAt)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>
    </div>
  );
}
