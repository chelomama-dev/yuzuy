import type { MonitorSummary, ProjectSummary } from '../../core/api/types';
import { MonitorsTable } from './MonitorsTable';

interface MonitorsPageProps {
  teamName: string;
  monitors: MonitorSummary[];
  projects: ProjectSummary[];
  isLoading: boolean;
  checkingMonitorId: string | null;
  checkError: string | null;
  onCheckNow: (monitorId: string) => void;
}

export function MonitorsPage({
  teamName,
  monitors,
  projects,
  isLoading,
  checkingMonitorId,
  checkError,
  onCheckNow,
}: MonitorsPageProps) {
  return (
    <div className="space-y-6">
      <header className="flex flex-col sm:flex-row sm:items-end justify-between gap-2">
        <div>
          <p className="text-xs uppercase tracking-wider text-[var(--ink-subtle)]">{teamName}</p>
          <h1 className="text-2xl font-bold tracking-tight mt-1">Monitores</h1>
        </div>
        <p className="text-xs text-[var(--ink-subtle)]">
          Haz clic en cualquier monitor para ver el desglose DNS/TCP/TLS/TTFB, SSL e historial.
        </p>
      </header>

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
