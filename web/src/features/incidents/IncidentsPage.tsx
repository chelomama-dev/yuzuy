import { useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { AlertTriangle, CheckCircle2 } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import type { IncidentSummary } from '../../core/api/types';
import { formatLocalDateTime } from '../../core/formatters';

interface IncidentsPageProps {
  teamName: string;
  incidents: IncidentSummary[];
  isLoading: boolean;
}

export function IncidentsPage({ teamName, incidents, isLoading }: IncidentsPageProps) {
  const { t } = useTranslation();
  const [statusFilter, setStatusFilter] = useState<'all' | 'open' | 'resolved'>('all');

  const filtered = useMemo(() => {
    if (statusFilter === 'all') return incidents;
    return incidents.filter((i) => i.status === statusFilter);
  }, [incidents, statusFilter]);

  return (
    <div className="space-y-6">
      <header className="flex flex-col sm:flex-row sm:items-end justify-between gap-3">
        <div>
          <p className="text-xs uppercase tracking-wider text-[var(--ink-subtle)]">{teamName}</p>
          <h1 className="text-2xl font-bold tracking-tight mt-1">{t('nav.incidents')}</h1>
        </div>

        <div className="flex items-center gap-1 rounded-lg border border-[var(--border)] bg-[var(--surface)] p-1">
          {[
            { value: 'all' as const, label: t('incidents.filter.all') },
            { value: 'open' as const, label: t('incidents.filter.open') },
            { value: 'resolved' as const, label: t('incidents.filter.resolved') },
          ].map((opt) => (
            <button
              key={opt.value}
              type="button"
              onClick={() => setStatusFilter(opt.value)}
              className={`px-3 py-1 rounded-md text-xs font-medium cursor-pointer ${
                statusFilter === opt.value
                  ? 'bg-[var(--yuzu-tint)] text-[var(--yuzu-ink)]'
                  : 'text-[var(--ink-muted)] hover:text-[var(--ink)]'
              }`}
            >
              {opt.label}
            </button>
          ))}
        </div>
      </header>

      <section className="rounded-xl border border-[var(--border)] bg-[var(--surface)] overflow-hidden">
        {isLoading ? (
          <div className="p-6 text-sm text-[var(--ink-muted)]">{t('incidents.loading')}</div>
        ) : filtered.length === 0 ? (
          <div className="p-8 text-center space-y-2">
            <CheckCircle2 className="h-8 w-8 text-[var(--up)] mx-auto" />
            <p className="text-sm font-medium">{t('incidents.emptyTitle')}</p>
            <p className="text-xs text-[var(--ink-muted)]">
              {t('incidents.emptyBody')}
            </p>
          </div>
        ) : (
          <ul className="divide-y divide-[var(--border)]">
            {filtered.map((incident) => {
              const isOpen = incident.status === 'open';
              const isDown = incident.severity === 'down';

              return (
                <li key={incident.incidentId}>
                  <Link
                    to={`/incidents/${incident.incidentId}`}
                    className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 px-5 py-4 hover:bg-[var(--surface-raised)] transition-colors"
                  >
                    <div className="space-y-1 min-w-0">
                      <div className="flex flex-wrap items-center gap-2">
                        <span
                          className="inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-xs font-medium"
                          style={{
                            backgroundColor: isOpen
                              ? isDown
                                ? 'var(--down-bg)'
                                : 'var(--degraded-bg)'
                              : 'var(--up-bg)',
                            color: isOpen
                              ? isDown
                                ? 'var(--down-ink)'
                                : 'var(--degraded-ink)'
                              : 'var(--up-ink)',
                          }}
                        >
                          {isOpen ? (
                            <AlertTriangle className="h-3 w-3" />
                          ) : (
                            <CheckCircle2 className="h-3 w-3" />
                          )}
                          {isOpen
                            ? isDown
                              ? t('incidents.badge.openDown')
                              : t('incidents.badge.openDegraded')
                            : t('incidents.badge.resolved')}
                        </span>

                        <span className="font-semibold text-sm text-[var(--ink)]">
                          {incident.monitorName}
                        </span>

                        {incident.acknowledgedAt && (
                          <span className="text-[11px] font-mono px-2 py-0.5 rounded bg-[var(--yuzu-tint)] text-[var(--yuzu-ink)]">
                            {t('incidents.acknowledged')}
                          </span>
                        )}
                      </div>

                      <p className="text-xs text-[var(--ink-muted)] truncate">
                        {incident.errorSummary ?? t('incidents.checkFailed')}
                      </p>
                    </div>

                    <div className="text-xs font-mono text-[var(--ink-subtle)] sm:text-right shrink-0 space-y-0.5">
                      <div>{t('incidents.startedAt', { date: formatLocalDateTime(incident.startedAt) })}</div>
                      {incident.resolvedAt && (
                        <div>{t('incidents.resolvedAt', { date: formatLocalDateTime(incident.resolvedAt) })}</div>
                      )}
                    </div>
                  </Link>
                </li>
              );
            })}
          </ul>
        )}
      </section>
    </div>
  );
}
