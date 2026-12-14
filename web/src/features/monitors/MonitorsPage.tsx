import { Link } from 'react-router-dom';
import { Plus } from 'lucide-react';
import { useTranslation } from 'react-i18next';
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
  const { t } = useTranslation();
  return (
    <div className="space-y-6">
      <header className="flex flex-col sm:flex-row sm:items-end justify-between gap-3">
        <div>
          <p className="text-xs uppercase tracking-wider text-[var(--ink-subtle)]">{teamName}</p>
          <h1 className="text-2xl font-bold tracking-tight mt-1">{t('nav.monitors')}</h1>
        </div>
        <Link
          to="/monitors/new"
          className="inline-flex items-center gap-1.5 rounded-xl bg-[var(--yuzu)] hover:bg-[var(--yuzu-hover)] text-[var(--on-yuzu)] font-semibold px-4 py-2 text-sm transition-colors self-start sm:self-auto"
        >
          <Plus className="h-4 w-4" />
          {t('monitors.new')}
        </Link>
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
