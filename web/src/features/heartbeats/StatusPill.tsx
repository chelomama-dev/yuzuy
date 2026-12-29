import { useTranslation } from 'react-i18next';
import type { MonitorStatus } from '../../core/api/types';
import { monitorStatusMeta } from '../../core/formatters';

export function StatusPill({ status }: { status: MonitorStatus }) {
  const { t } = useTranslation();
  const meta = monitorStatusMeta[status];
  return (
    <span
      className="inline-flex items-center gap-1.5 px-2.5 py-0.5 rounded-full text-xs font-medium"
      style={{ backgroundColor: meta.bg, color: meta.ink }}
    >
      <span className="h-1.5 w-1.5 rounded-full" style={{ backgroundColor: meta.dot }} />
      {t(`status.${status}`)}
    </span>
  );
}
