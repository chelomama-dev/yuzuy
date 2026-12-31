import { useEffect, useRef, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ArrowLeft, Lock, Pause, Pencil, Play, ShieldAlert, ShieldCheck, Trash2 } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { useAuth } from '../../core/auth/AuthContext';
import { CheckHistoryTable } from './CheckHistoryTable';
import { barSizeFor, groupBuckets, type BarSize } from './latencyBars';
import type { CheckResult, HourlyStatBucket, MonitorAssertion } from '../../core/api/types';
import {
  formatInterval,
  formatLocalDate,
  formatLocalDateTime,
  formatLocalDay,
  formatLocalHour,
  monitorStatusMeta,
} from '../../core/formatters';

interface MonitorDetailPageProps {
  teamId: string;
}

const phaseColors = [
  { key: 'dnsMs' as const, label: 'DNS', color: '#38bdf8' },
  { key: 'tcpMs' as const, label: 'TCP', color: '#818cf8' },
  { key: 'tlsMs' as const, label: 'TLS', color: '#c084fc' },
  { key: 'ttfbMs' as const, label: 'TTFB', color: '#d9e021' },
];

const PENDING_POLL_INTERVAL_MS = 3000;
const PENDING_POLL_LIMIT_MS = 2 * 60 * 1000;

export function MonitorDetailPage({ teamId }: MonitorDetailPageProps) {
  const { t } = useTranslation();
  const { monitorId = '' } = useParams();
  const navigate = useNavigate();
  const { apiClient } = useAuth();
  const queryClient = useQueryClient();
  const [hours, setHours] = useState<number>(24);
  const [openedAt] = useState(() => Date.now());

  const monitorQuery = useQuery({
    queryKey: ['monitor', teamId, monitorId],
    queryFn: () => apiClient.getMonitor(teamId, monitorId),
    enabled: Boolean(teamId && monitorId),
    // A new monitor gets its first check within seconds: look again until it lands, for a while.
    refetchInterval: (query) =>
      query.state.data?.status === 'pending' && Date.now() - openedAt < PENDING_POLL_LIMIT_MS
        ? PENDING_POLL_INTERVAL_MS
        : false,
  });

  const monitorStatus = monitorQuery.data?.status;
  const previousStatus = useRef(monitorStatus);
  useEffect(() => {
    if (previousStatus.current === 'pending' && monitorStatus && monitorStatus !== 'pending') {
      // The first result landed: bring in its check and stats, and the list's status.
      void queryClient.invalidateQueries({ queryKey: ['monitor-checks', teamId, monitorId] });
      void queryClient.invalidateQueries({ queryKey: ['monitor-stats', teamId, monitorId] });
      void queryClient.invalidateQueries({ queryKey: ['monitors', teamId] });
    }
    previousStatus.current = monitorStatus;
  }, [monitorStatus, queryClient, teamId, monitorId]);

  const checksQuery = useQuery({
    queryKey: ['monitor-checks', teamId, monitorId],
    queryFn: () => apiClient.getMonitorChecks(teamId, monitorId, 100),
    enabled: Boolean(teamId && monitorId),
  });

  const statsQuery = useQuery({
    queryKey: ['monitor-stats', teamId, monitorId, hours],
    queryFn: () => apiClient.getMonitorStats(teamId, monitorId, hours),
    enabled: Boolean(teamId && monitorId),
  });

  const checkNowMutation = useMutation({
    mutationFn: () => apiClient.runCheckNow(teamId, monitorId),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['monitor', teamId, monitorId] }),
        queryClient.invalidateQueries({ queryKey: ['monitor-checks', teamId, monitorId] }),
        queryClient.invalidateQueries({ queryKey: ['monitor-stats', teamId, monitorId] }),
        queryClient.invalidateQueries({ queryKey: ['monitors', teamId] }),
      ]);
    },
  });

  const togglePauseMutation = useMutation({
    mutationFn: (isPaused: boolean) => apiClient.updateMonitor(teamId, monitorId, { isPaused }),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['monitor', teamId, monitorId] }),
        queryClient.invalidateQueries({ queryKey: ['monitors', teamId] }),
      ]);
    },
  });

  const deleteMutation = useMutation({
    mutationFn: () => apiClient.deleteMonitor(teamId, monitorId),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['monitors', teamId] });
      navigate('/monitors');
    },
  });

  if (monitorQuery.isLoading) {
    return <div className="text-sm text-[var(--ink-muted)]">{t('monitorDetail.loading')}</div>;
  }

  if (monitorQuery.isError || !monitorQuery.data) {
    return (
      <div className="space-y-4">
        <Link
          to="/monitors"
          className="inline-flex items-center gap-1.5 text-xs text-[var(--ink-muted)] hover:text-[var(--ink)]"
        >
          <ArrowLeft className="h-3.5 w-3.5" />
          {t('monitorDetail.back')}
        </Link>
        <div
          role="alert"
          className="rounded-xl border border-[var(--down)] bg-[var(--down-bg)] text-[var(--down-ink)] p-4 text-sm"
        >
          {t('monitorDetail.loadFailed')}
        </div>
      </div>
    );
  }

  const monitor = monitorQuery.data;
  const checks = checksQuery.data ?? [];
  const latestCheck = checks[0] ?? null;
  const buckets = statsQuery.data?.buckets ?? [];
  const statusMeta = monitorStatusMeta[monitor.status];
  const sslWarning = monitor.sslDaysRemaining != null && monitor.sslDaysRemaining <= 14;

  return (
    <div className="space-y-4">
      <div className="flex flex-col sm:flex-row sm:items-start justify-between gap-4">
        <div className="space-y-2">
          <Link
            to="/monitors"
            className="inline-flex items-center gap-1.5 text-xs text-[var(--ink-muted)] hover:text-[var(--ink)]"
          >
            <ArrowLeft className="h-3.5 w-3.5" />
            {t('monitorDetail.back')}
          </Link>

          <div className="flex flex-wrap items-center gap-3">
            <h1 className="text-2xl font-bold tracking-tight">{monitor.name}</h1>
            <span
              className="inline-flex items-center gap-1.5 px-2.5 py-0.5 rounded-full text-xs font-medium"
              style={{ backgroundColor: statusMeta.bg, color: statusMeta.ink }}
            >
              <span
                className="h-1.5 w-1.5 rounded-full"
                style={{ backgroundColor: statusMeta.dot }}
              />
              {t(`status.${monitor.status}`)}
            </span>
          </div>

          <p className="font-mono text-xs text-[var(--ink-muted)] break-all">
            <span className="font-semibold text-[var(--ink)] mr-2">{monitor.httpMethod}</span>
            {monitor.url}
          </p>
          {monitor.status === 'pending' && (
            <p role="status" className="text-xs text-[var(--ink-muted)]">
              {t('monitorDetail.waitingFirstCheck')}
            </p>
          )}
        </div>

        <div className="flex flex-wrap items-center gap-2 shrink-0">
          <button
            type="button"
            disabled={checkNowMutation.isPending}
            onClick={() => checkNowMutation.mutate()}
            className="inline-flex items-center gap-2 rounded-xl bg-[var(--yuzu)] hover:bg-[var(--yuzu-hover)] text-[var(--on-yuzu)] font-semibold px-4 py-2 text-sm transition-colors disabled:opacity-50 cursor-pointer"
          >
            <Play className="h-4 w-4" />
            {checkNowMutation.isPending ? t('monitors.checking') : t('monitorDetail.checkNow')}
          </button>

          <Link
            to={`/monitors/${monitor.monitorId}/edit`}
            className="inline-flex items-center gap-1.5 rounded-xl border border-[var(--border)] bg-[var(--surface)] hover:border-[var(--yuzu)] px-3 py-2 text-sm"
          >
            <Pencil className="h-4 w-4" />
            {t('common.edit')}
          </Link>

          <button
            type="button"
            disabled={togglePauseMutation.isPending}
            onClick={() => togglePauseMutation.mutate(!monitor.isPaused)}
            className="inline-flex items-center gap-1.5 rounded-xl border border-[var(--border)] bg-[var(--surface)] hover:border-[var(--yuzu)] px-3 py-2 text-sm cursor-pointer disabled:opacity-50"
          >
            <Pause className="h-4 w-4" />
            {monitor.isPaused ? t('monitorDetail.resume') : t('monitorDetail.pause')}
          </button>

          <button
            type="button"
            disabled={deleteMutation.isPending}
            onClick={() => deleteMutation.mutate()}
            aria-label={t('monitorDetail.delete')}
            className="inline-flex items-center gap-1.5 rounded-xl border border-[var(--border)] bg-[var(--surface)] hover:border-[var(--down)] hover:text-[var(--down-ink)] px-3 py-2 text-sm cursor-pointer disabled:opacity-50"
          >
            <Trash2 className="h-4 w-4" />
          </button>
        </div>
      </div>

      {checkNowMutation.isError && (
        <div
          role="alert"
          className="rounded-lg border border-[var(--down)] bg-[var(--down-bg)] text-[var(--down-ink)] px-4 py-3 text-sm"
        >
          {checkNowMutation.error instanceof Error
            ? checkNowMutation.error.message
            : t('monitors.checkNowFailed')}
        </div>
      )}

      {monitor.blockedInSpainBy != null && monitor.blockedInSpainBy.length > 0 && (
        <section
          aria-labelledby="blocked-in-spain"
          className="rounded-xl border border-[var(--degraded)] bg-[var(--degraded-bg)] text-[var(--degraded-ink)] px-4 py-3 text-sm space-y-1"
        >
          <h2 id="blocked-in-spain" className="font-semibold">
            {t('monitorDetail.blockedInSpainTitle', { operators: monitor.blockedInSpainBy.join(', ') })}
          </h2>
          <p>{t('monitorDetail.blockedInSpainBody')}</p>
          <p className="text-xs">
            {t('monitorDetail.blockedInSpainSource')}{' '}
            <a href="https://hayahora.futbol/" target="_blank" rel="noreferrer" className="underline">
              hayahora.futbol
            </a>
          </p>
        </section>
      )}

      <section className="grid grid-cols-2 lg:grid-cols-4 gap-3">
        <StatCard
          label={t('monitors.columns.uptime24h')}
          value={monitor.uptime24hPercent != null ? `${monitor.uptime24hPercent.toFixed(2)} %` : '—'}
        />
        <StatCard
          label={t('monitorDetail.lastLatency')}
          value={monitor.lastTotalMs != null ? `${monitor.lastTotalMs} ms` : '—'}
        />
        <StatCard label={t('monitorForm.interval')} value={formatInterval(monitor.intervalSeconds)} />
        <StatCard label={t('monitorDetail.lastCheck')} value={formatLocalDateTime(monitor.lastCheckedAt)} compact />
      </section>

      <div className="grid grid-cols-1 lg:grid-cols-3 gap-4">
        <div className="lg:col-span-2 space-y-4">
          <LatencyBreakdownCard latestCheck={latestCheck} />
          <LatencyChart
            buckets={buckets}
            hours={hours}
            onChangeHours={setHours}
            isLoading={statsQuery.isLoading}
          />
        </div>

        <div className="space-y-4">
          <section className="rounded-xl border border-[var(--border)] bg-[var(--surface)] p-5 space-y-3">
            <div className="flex items-center justify-between">
              <h2 className="font-semibold text-sm flex items-center gap-2">
                <Lock className="h-4 w-4 text-[var(--yuzu-ink)]" />
                {t('monitorDetail.sslTitle')}
              </h2>
              {monitor.sslDaysRemaining != null && (
                <span
                  className="text-xs font-mono px-2 py-0.5 rounded-full"
                  style={{
                    backgroundColor: sslWarning ? 'var(--degraded-bg)' : 'var(--up-bg)',
                    color: sslWarning ? 'var(--degraded-ink)' : 'var(--up-ink)',
                  }}
                >
                  {t('monitorDetail.days', { count: monitor.sslDaysRemaining })}
                </span>
              )}
            </div>

            {monitor.sslDaysRemaining == null ? (
              <p className="text-xs text-[var(--ink-muted)]">
                {t('monitorDetail.noSsl')}
              </p>
            ) : (
              <dl className="space-y-2 text-xs">
                <div className="flex justify-between gap-2">
                  <dt className="text-[var(--ink-subtle)]">{t('monitorDetail.expiresOn')}</dt>
                  <dd className="font-mono text-[var(--ink)]">
                    {formatLocalDate(monitor.sslExpiresAt)}
                  </dd>
                </div>
                <div className="space-y-1">
                  <dt className="text-[var(--ink-subtle)]">{t('monitorDetail.issuer')}</dt>
                  <dd className="font-mono text-[var(--ink-muted)] break-words">
                    {monitor.sslIssuer ?? '—'}
                  </dd>
                </div>
              </dl>
            )}
          </section>

          <section className="rounded-xl border border-[var(--border)] bg-[var(--surface)] p-5 space-y-3">
            <h2 className="font-semibold text-sm">{t('monitorForm.assertions', { count: monitor.assertions.length })}</h2>
            {monitor.assertions.length === 0 ? (
              <p className="text-xs text-[var(--ink-muted)]">{t('monitorDetail.noAssertions')}</p>
            ) : (
              <ul className="space-y-2">
                {monitor.assertions.map((a) => (
                  <AssertionRow key={a.assertionId} assertion={a} />
                ))}
              </ul>
            )}

            <div className="pt-2 border-t border-[var(--border)] text-xs text-[var(--ink-subtle)] space-y-1">
              <div>
                {t('monitorDetail.encryptedHeaders')}{' '}
                <span className="font-mono text-[var(--ink-muted)]">
                  {monitor.headerNames.length > 0 ? monitor.headerNames.join(', ') : t('monitorDetail.none')}
                </span>
              </div>
              <div>
                {t('monitorDetail.customBody')}{' '}
                <span className="font-mono text-[var(--ink-muted)]">
                  {monitor.hasBody ? t('monitorDetail.bodyEncrypted') : t('common.no')}
                </span>
              </div>
            </div>
          </section>
        </div>
      </div>

      <CheckHistoryTable checks={checks} isLoading={checksQuery.isLoading} />
    </div>
  );
}

function StatCard({
  label,
  value,
  compact = false,
}: {
  label: string;
  value: string;
  compact?: boolean;
}) {
  return (
    <div className="rounded-xl border border-[var(--border)] bg-[var(--surface)] p-4">
      <div className="text-xs text-[var(--ink-muted)]">{label}</div>
      <div className={`font-bold font-mono mt-2 ${compact ? 'text-sm' : 'text-2xl'}`}>{value}</div>
    </div>
  );
}

function LatencyBreakdownCard({ latestCheck }: { latestCheck: CheckResult | null }) {
  const { t } = useTranslation();
  const total = latestCheck?.totalMs ?? 0;

  return (
    <section className="rounded-xl border border-[var(--border)] bg-[var(--surface)] p-5 space-y-3">
      <div className="flex items-center justify-between">
        <h2 className="font-semibold text-sm">{t('monitorDetail.breakdownTitle')}</h2>
        {latestCheck?.totalMs != null && (
          <span className="font-mono text-xs text-[var(--ink-muted)]">
            Total: <strong className="text-[var(--ink)]">{latestCheck.totalMs} ms</strong>
          </span>
        )}
      </div>

      {!latestCheck || total <= 0 ? (
        <p className="text-xs text-[var(--ink-muted)]">{t('monitorDetail.noPhases')}</p>
      ) : (
        <>
          <div className="h-3 w-full rounded-full overflow-hidden flex bg-[var(--surface-raised)]">
            {phaseColors.map(({ key, label, color }) => {
              const ms = latestCheck[key] ?? 0;
              const pct = Math.max(0, Math.min(100, (ms / total) * 100));
              if (pct <= 0) return null;
              return (
                <div
                  key={key}
                  title={`${label}: ${ms} ms`}
                  style={{ width: `${pct}%`, backgroundColor: color }}
                />
              );
            })}
          </div>

          <div className="grid grid-cols-2 sm:grid-cols-4 gap-3">
            {phaseColors.map(({ key, label, color }) => (
              <div
                key={key}
                className="rounded-lg border border-[var(--border)] bg-[var(--surface-raised)] px-3 py-2"
              >
                <div className="flex items-center gap-1.5 text-xs text-[var(--ink-subtle)]">
                  <span className="h-2 w-2 rounded-full" style={{ backgroundColor: color }} />
                  {label}
                </div>
                <div className="font-mono text-sm font-semibold mt-1">
                  {latestCheck[key] != null ? `${latestCheck[key]} ms` : '—'}
                </div>
              </div>
            ))}
          </div>
        </>
      )}
    </section>
  );
}

function formatBarPeriod(start: string, size: BarSize): string {
  if (size === 'hour') return formatLocalHour(start);
  if (size === 'day') return formatLocalDay(start);
  const end = new Date(start);
  end.setHours(end.getHours() + 6);
  return `${formatLocalDay(start)}, ${formatLocalHour(start)}–${formatLocalHour(end.toISOString())}`;
}

function LatencyChart({
  buckets,
  hours,
  onChangeHours,
  isLoading,
}: {
  buckets: HourlyStatBucket[];
  hours: number;
  onChangeHours: (hours: number) => void;
  isLoading: boolean;
}) {
  const { t } = useTranslation();
  const size = barSizeFor(hours);
  const bars = groupBuckets(buckets, size);
  const formatEdge = size === 'hour' ? formatLocalHour : formatLocalDay;
  const maxMs = Math.max(100, ...bars.map((b) => b.p95TotalMs));

  return (
    <section className="rounded-xl border border-[var(--border)] bg-[var(--surface)] p-5 space-y-3">
      <div className="flex items-center justify-between gap-2">
        <div>
          <h2 className="font-semibold text-sm">{t(`monitorDetail.latencyTitle.${size}`)}</h2>
          <p className="text-xs text-[var(--ink-muted)] mt-0.5">
            {t('monitorDetail.hourlyHint')}
          </p>
        </div>
        <div className="flex items-center gap-1">
          {[
            { value: 24, label: '24h' },
            { value: 168, label: '7d' },
            { value: 720, label: '30d' },
          ].map((opt) => (
            <button
              key={opt.value}
              type="button"
              onClick={() => onChangeHours(opt.value)}
              className={`px-2.5 py-1 rounded-md text-xs font-mono cursor-pointer ${
                hours === opt.value
                  ? 'bg-[var(--yuzu-tint)] text-[var(--yuzu-ink)]'
                  : 'text-[var(--ink-muted)] hover:bg-[var(--surface-raised)]'
              }`}
            >
              {opt.label}
            </button>
          ))}
        </div>
      </div>

      {isLoading ? (
        <div className="h-36 flex items-center justify-center text-xs text-[var(--ink-muted)]">
          {t('monitorDetail.loadingStats')}
        </div>
      ) : bars.length === 0 ? (
        <div className="h-36 flex items-center justify-center text-xs text-[var(--ink-muted)]">
          {t('monitorDetail.noStats')}
        </div>
      ) : (
        <div className="space-y-2">
          <div
            className="h-40 flex items-end gap-0.5 sm:gap-1.5 pt-2"
            role="img"
            aria-label={t(`monitorDetail.latencyTitle.${size}`)}
          >
            {bars.map((b) => {
              const p95Pct = Math.max(6, Math.round((b.p95TotalMs / maxMs) * 100));
              const avgPct = Math.max(4, Math.round((b.avgTotalMs / maxMs) * 100));
              const barColor =
                b.downChecks > 0
                  ? 'var(--down)'
                  : b.degradedChecks > 0
                    ? 'var(--degraded)'
                    : 'var(--yuzu)';

              return (
                <div
                  key={b.bucketStart}
                  className="flex-1 min-w-0 h-full flex flex-col justify-end group relative"
                  title={t('monitorDetail.barTooltip', {
                    period: formatBarPeriod(b.bucketStart, size),
                    avg: b.avgTotalMs,
                    p95: b.p95TotalMs,
                    uptime: b.uptimePercent.toFixed(1),
                  })}
                >
                  <div
                    className="w-full rounded-t bg-[var(--surface-raised)] border border-[var(--border)] flex flex-col justify-end overflow-hidden"
                    style={{ height: `${p95Pct}%` }}
                  >
                    <div
                      className="w-full rounded-t"
                      style={{ height: `${Math.min(100, Math.round((avgPct / p95Pct) * 100))}%`, backgroundColor: barColor }}
                    />
                  </div>
                </div>
              );
            })}
          </div>
          <div className="flex justify-between text-[11px] font-mono text-[var(--ink-subtle)]">
            <span>{formatEdge(bars[0].bucketStart)}</span>
            <span>{t('monitorDetail.slowest', { ms: maxMs })}</span>
            <span>{formatEdge(bars[bars.length - 1].bucketStart)}</span>
          </div>
        </div>
      )}
    </section>
  );
}

function AssertionRow({ assertion }: { assertion: MonitorAssertion }) {
  const { t } = useTranslation();
  const isDown = assertion.severity === 'down';
  return (
    <li className="rounded-lg border border-[var(--border)] bg-[var(--surface-raised)] px-3 py-2 text-xs flex items-start justify-between gap-2">
      <div className="space-y-0.5 min-w-0">
        <div className="font-mono font-semibold text-[var(--ink)]">
          {assertion.type}
          {assertion.target ? ` (${assertion.target})` : ''}
        </div>
        <div className="font-mono text-[var(--ink-muted)] truncate">
          {assertion.operator} {assertion.expectedValue ?? ''}
        </div>
      </div>
      <span
        className="inline-flex items-center gap-1 px-2 py-0.5 rounded text-[11px] shrink-0"
        style={{
          backgroundColor: isDown ? 'var(--down-bg)' : 'var(--degraded-bg)',
          color: isDown ? 'var(--down-ink)' : 'var(--degraded-ink)',
        }}
      >
        {isDown ? <ShieldAlert className="h-3 w-3" /> : <ShieldCheck className="h-3 w-3" />}
        {isDown ? t('status.down') : t('status.degraded')}
      </span>
    </li>
  );
}
