import type { IncidentSummary, MonitorStatus, MonitorSummary } from '../../core/api/types';

interface DashboardPageProps {
  teamName: string;
  monitors: MonitorSummary[];
  incidents: IncidentSummary[];
  isLoading: boolean;
}

const statusMeta: Record<MonitorStatus, { label: string; bg: string; ink: string }> = {
  Up: { label: 'Activo', bg: 'var(--up-bg)', ink: 'var(--up-ink)' },
  Degraded: { label: 'Degradado', bg: 'var(--degraded-bg)', ink: 'var(--degraded-ink)' },
  Down: { label: 'Caído', bg: 'var(--down-bg)', ink: 'var(--down-ink)' },
  Unknown: { label: 'Pendiente', bg: 'var(--surface-raised)', ink: 'var(--ink-muted)' },
};

export function DashboardPage({ teamName, monitors, incidents, isLoading }: DashboardPageProps) {
  const upCount = monitors.filter((m) => m.status === 'Up').length;
  const degradedCount = monitors.filter((m) => m.status === 'Degraded').length;
  const downCount = monitors.filter((m) => m.status === 'Down').length;
  const openIncidents = incidents.filter((i) => i.status !== 'Resolved').length;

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

      <section className="rounded-xl border border-[var(--border)] bg-[var(--surface)] overflow-hidden">
        <div className="px-5 py-4 border-b border-[var(--border)] flex items-center justify-between">
          <h2 className="font-semibold text-sm">Monitores ({monitors.length})</h2>
        </div>

        {isLoading ? (
          <div className="p-6 text-sm text-[var(--ink-muted)]">Cargando monitores...</div>
        ) : monitors.length === 0 ? (
          <div className="p-6 text-sm text-[var(--ink-muted)]">
            No hay monitores configurados en este equipo todavía.
          </div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm">
              <thead className="border-b border-[var(--border)] text-xs uppercase tracking-wider text-[var(--ink-subtle)]">
                <tr>
                  <th className="px-5 py-3 font-medium">Estado</th>
                  <th className="px-5 py-3 font-medium">Monitor</th>
                  <th className="px-5 py-3 font-medium">Endpoint</th>
                  <th className="px-5 py-3 font-medium">Latencia</th>
                  <th className="px-5 py-3 font-medium">SSL</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-[var(--border)]">
                {monitors.map((monitor) => {
                  const meta = statusMeta[monitor.status];
                  return (
                    <tr key={monitor.id} className="hover:bg-[var(--surface-raised)]">
                      <td className="px-5 py-3.5">
                        <span
                          className="inline-flex items-center px-2.5 py-0.5 rounded-full text-xs font-medium"
                          style={{ backgroundColor: meta.bg, color: meta.ink }}
                        >
                          {meta.label}
                        </span>
                      </td>
                      <td className="px-5 py-3.5 font-medium">
                        <div>{monitor.name}</div>
                        {monitor.projectName && (
                          <div className="text-xs text-[var(--ink-subtle)]">
                            {monitor.projectName}
                          </div>
                        )}
                      </td>
                      <td className="px-5 py-3.5 font-mono text-xs text-[var(--ink-muted)]">
                        <span className="font-semibold text-[var(--ink)] mr-1.5">
                          {monitor.method}
                        </span>
                        {monitor.url}
                      </td>
                      <td className="px-5 py-3.5 font-mono text-xs">
                        {monitor.lastLatencyMs != null ? `${monitor.lastLatencyMs} ms` : '—'}
                      </td>
                      <td className="px-5 py-3.5 font-mono text-xs">
                        {monitor.sslDaysRemaining != null ? `${monitor.sslDaysRemaining} d` : '—'}
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}
      </section>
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
