import type { IncidentSummary, MonitorSummary, ProjectSummary } from '../../core/api/types';
import { MonitorsTable } from '../monitors/MonitorsTable';

interface DashboardPageProps {
  teamName: string;
  monitors: MonitorSummary[];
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
  projects,
  incidents,
  isLoading,
  checkingMonitorId,
  checkError,
  onCheckNow,
}: DashboardPageProps) {
  const upCount = monitors.filter((m) => m.status === 'up').length;
  const degradedCount = monitors.filter((m) => m.status === 'degraded').length;
  const downCount = monitors.filter((m) => m.status === 'down').length;
  const openIncidents = incidents.filter((i) => i.status === 'open').length;

  return (
    <div className="space-y-6">
      <header>
        <p className="text-xs uppercase tracking-wider text-[var(--ink-subtle)]">Panel del equipo</p>
        <h1 className="text-2xl font-bold tracking-tight mt-1">{teamName}</h1>
      </header>

      <section className="grid grid-cols-2 lg:grid-cols-4 gap-4" aria-label="Resumen de estado">
        <KpiCard label="Activos" value={upCount} accent="var(--up)" />
        <KpiCard label="Degradados" value={degradedCount} accent="var(--degraded)" />
        <KpiCard label="Caídos" value={downCount} accent="var(--down)" />
        <KpiCard label="Incidentes abiertos" value={openIncidents} accent="var(--yuzu)" />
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
