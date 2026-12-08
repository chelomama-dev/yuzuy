import type { CheckStatus, MonitorStatus } from './api/types';

export const monitorStatusMeta: Record<
  MonitorStatus | CheckStatus,
  { label: string; bg: string; ink: string; dot: string }
> = {
  pending: {
    label: 'Pendiente',
    bg: 'var(--surface-raised)',
    ink: 'var(--ink-muted)',
    dot: 'var(--yuzu)',
  },
  up: { label: 'Activo', bg: 'var(--up-bg)', ink: 'var(--up-ink)', dot: 'var(--up)' },
  degraded: {
    label: 'Degradado',
    bg: 'var(--degraded-bg)',
    ink: 'var(--degraded-ink)',
    dot: 'var(--degraded)',
  },
  down: { label: 'Caído', bg: 'var(--down-bg)', ink: 'var(--down-ink)', dot: 'var(--down)' },
  paused: {
    label: 'Pausado',
    bg: 'var(--surface-raised)',
    ink: 'var(--ink-muted)',
    dot: 'var(--ink-subtle)',
  },
};

const dateTimeFormatter = new Intl.DateTimeFormat('es-ES', {
  dateStyle: 'short',
  timeStyle: 'medium',
});

const shortDateFormatter = new Intl.DateTimeFormat('es-ES', {
  dateStyle: 'medium',
});

const hourFormatter = new Intl.DateTimeFormat('es-ES', {
  hour: '2-digit',
  minute: '2-digit',
});

export function formatLocalDateTime(iso: string | null | undefined): string {
  if (!iso) return '—';
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return '—';
  return dateTimeFormatter.format(date);
}

export function formatLocalDate(iso: string | null | undefined): string {
  if (!iso) return '—';
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return '—';
  return shortDateFormatter.format(date);
}

export function formatLocalHour(iso: string): string {
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return '';
  return hourFormatter.format(date);
}

export function formatInterval(seconds: number): string {
  if (seconds < 60) return `${seconds}s`;
  if (seconds < 3600) return `${Math.round(seconds / 60)} min`;
  return `${Math.round(seconds / 3600)} h`;
}
