import { Link } from 'react-router-dom';
import { Plus } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import type { HeartbeatSummary, IncidentSummary, MonitorSummary, ProjectSummary } from '../../core/api/types';
import { MonitorsTable } from '../monitors/MonitorsTable';

interface DashboardPageProps {
  teamName: string;
  monitors: MonitorSummary[];
  heartbeats: HeartbeatSummary[];
  projects: ProjectSummary[];
  incidents: IncidentSummary[];
  isLoading: boolean;
  checkingMonitorId: string | null;
  checkError: string | null;
  onCheckNow: (monitorId: string) => void;
}

export function DashboardPage({
  teamName,
  monitors,
  heartbeats,
  projects,
  incidents,
  isLoading,
  checkingMonitorId,
  checkError,
  onCheckNow,
}: DashboardPageProps) {
  const { t } = useTranslation();
  const all = [...monitors, ...heartbeats];
  const upCount = all.filter((m) => m.status === 'up').length;
  const degradedCount = all.filter((m) => m.status === 'degraded').length;
  const downCount = all.filter((m) => m.status === 'down').length;
  const openIncidents = incidents.filter((i) => i.status === 'open').length;

  return (
    <div className="space-y-6">
      <header className="flex flex-col sm:flex-row sm:items-end justify-between gap-3">
        <div>
          <p className="text-xs uppercase tracking-wider text-[var(--ink-subtle)]">{t('dashboard.eyebrow')}</p>
          <h1 className="text-2xl font-bold tracking-tight mt-1">{teamName}</h1>
        </div>
        <Link
          to="/monitors/new"
          className="inline-flex items-center gap-1.5 rounded-xl bg-[var(--yuzu)] hover:bg-[var(--yuzu-hover)] text-[var(--on-yuzu)] font-semibold px-4 py-2 text-sm transition-colors self-start sm:self-auto"
        >
          <Plus className="h-4 w-4" />
          {t('monitors.new')}
        </Link>
      </header>

      <section className="grid grid-cols-2 lg:grid-cols-4 gap-4" aria-label={t('dashboard.summary')}>
        <KpiCard label={t('statusFilter.up')} value={upCount} accent="var(--up)" />
        <KpiCard label={t('statusFilter.degraded')} value={degradedCount} accent="var(--degraded)" />
        <KpiCard label={t('statusFilter.down')} value={downCount} accent="var(--down)" />
        <KpiCard label={t('dashboard.openIncidents')} value={openIncidents} accent="var(--yuzu)" />
      </section>

      <MonitorsTable
        monitors={monitors}
        projects={projects}
        isLoading={isLoading}
        checkingMonitorId={checkingMonitorId}
        checkError={checkError}
        onCheckNow={onCheckNow}
      />
    </div>
  );
}

function KpiCard({ label, value, accent }: { label: string; value: number; accent: string }) {
  return (
    <div className="rounded-xl border border-[var(--border)] bg-[var(--surface)] p-4">
      <div className="flex items-center justify-between">
        <span className="text-xs text-[var(--ink-muted)]">{label}</span>
        <span className="h-2.5 w-2.5 rounded-full" style={{ backgroundColor: accent }} />
      </div>
      <div className="text-3xl font-bold font-mono mt-2">{value}</div>
    </div>
  );
}
