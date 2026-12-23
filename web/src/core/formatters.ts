import type { CheckStatus, MonitorStatus } from './api/types';
import { currentLanguage } from '../i18n';

/** Colours per status; the label comes from `status.<status>` in the translations. */
export const monitorStatusMeta: Record<
  MonitorStatus | CheckStatus,
  { bg: string; ink: string; dot: string }
> = {
  pending: { bg: 'var(--surface-raised)', ink: 'var(--ink-muted)', dot: 'var(--yuzu)' },
  up: { bg: 'var(--up-bg)', ink: 'var(--up-ink)', dot: 'var(--up)' },
  degraded: { bg: 'var(--degraded-bg)', ink: 'var(--degraded-ink)', dot: 'var(--degraded)' },
  down: { bg: 'var(--down-bg)', ink: 'var(--down-ink)', dot: 'var(--down)' },
  paused: { bg: 'var(--surface-raised)', ink: 'var(--ink-muted)', dot: 'var(--ink-subtle)' },
};

/**
 * The Intl locale for the UI language: es-ES for Spanish; for English, the browser's English variant
 * (en-US keeps its 12-hour clock), en-GB otherwise.
 */
export function uiLocale(): string {
  if (currentLanguage() === 'es') return 'es-ES';
  const browser = navigator.language;
  return browser?.toLowerCase().startsWith('en') ? browser : 'en-GB';
}

const formatters = new Map<string, Intl.DateTimeFormat>();

function formatter(kind: 'dateTime' | 'date' | 'day' | 'hour'): Intl.DateTimeFormat {
  const locale = uiLocale();
  const key = `${locale}:${kind}`;
  let cached = formatters.get(key);
  if (!cached) {
    const options: Intl.DateTimeFormatOptions =
      kind === 'dateTime'
        ? { dateStyle: 'short', timeStyle: 'medium' }
        : kind === 'date'
          ? { dateStyle: 'medium' }
          : kind === 'day'
            ? { weekday: 'short', day: 'numeric', month: 'short' }
            : { hour: '2-digit', minute: '2-digit' };
    cached = new Intl.DateTimeFormat(locale, options);
    formatters.set(key, cached);
  }
  return cached;
}

function parse(iso: string | null | undefined): Date | null {
  if (!iso) return null;
  const date = new Date(iso);
  return Number.isNaN(date.getTime()) ? null : date;
}

export function formatLocalDateTime(iso: string | null | undefined): string {
  const date = parse(iso);
  return date ? formatter('dateTime').format(date) : '—';
}

export function formatLocalDate(iso: string | null | undefined): string {
  const date = parse(iso);
  return date ? formatter('date').format(date) : '—';
}

export function formatLocalDay(iso: string): string {
  const date = parse(iso);
  return date ? formatter('day').format(date) : '';
}

export function formatLocalHour(iso: string): string {
  const date = parse(iso);
  return date ? formatter('hour').format(date) : '';
}

export function formatInterval(seconds: number): string {
  if (seconds < 60) return `${seconds}s`;
  if (seconds < 3600) return `${Math.round(seconds / 60)} min`;
  return `${Math.round(seconds / 3600)} h`;
}
