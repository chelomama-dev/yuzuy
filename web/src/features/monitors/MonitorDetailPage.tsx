import { useEffect, useRef, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ArrowLeft, Lock, Pause, Pencil, Play, ShieldAlert, ShieldCheck, Trash2 } from 'lucide-react';
import { useAuth } from '../../core/auth/AuthContext';
import type { CheckResult, HourlyStatBucket, MonitorAssertion } from '../../core/api/types';
import {
  formatInterval,
  formatLocalDate,
  formatLocalDateTime,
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
    queryFn: () => apiClient.getMonitorChecks(teamId, monitorId, 30),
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
    return <div className="text-sm text-[var(--ink-muted)]">Cargando detalle del monitor...</div>;
  }

  if (monitorQuery.isError || !monitorQuery.data) {
    return (
      <div className="space-y-4">
        <Link
          to="/monitors"
          className="inline-flex items-center gap-1.5 text-xs text-[var(--ink-muted)] hover:text-[var(--ink)]"
        >
          <ArrowLeft className="h-3.5 w-3.5" />
          Volver a monitores
        </Link>
        <div
          role="alert"
          className="rounded-xl border border-[var(--down)] bg-[var(--down-bg)] text-[var(--down-ink)] p-4 text-sm"
        >
          No se pudo cargar este monitor.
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
    <div className="space-y-6">
      <div className="flex flex-col sm:flex-row sm:items-start justify-between gap-4">
        <div className="space-y-2">
          <Link
            to="/monitors"
            className="inline-flex items-center gap-1.5 text-xs text-[var(--ink-muted)] hover:text-[var(--ink)]"
          >
            <ArrowLeft className="h-3.5 w-3.5" />
            Volver a monitores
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
              {statusMeta.label}
            </span>
          </div>

          <p className="font-mono text-xs text-[var(--ink-muted)] break-all">
            <span className="font-semibold text-[var(--ink)] mr-2">{monitor.httpMethod}</span>
            {monitor.url}
          </p>
          {monitor.status === 'pending' && (
            <p role="status" className="text-xs text-[var(--ink-muted)]">
              Esperando la primera comprobación. Se actualiza sola en unos segundos.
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
            {checkNowMutation.isPending ? 'Comprobando...' : 'Comprobar ahora'}
          </button>

          <Link
            to={`/monitors/${monitor.monitorId}/edit`}
            className="inline-flex items-center gap-1.5 rounded-xl border border-[var(--border)] bg-[var(--surface)] hover:border-[var(--yuzu)] px-3 py-2 text-sm"
          >
            <Pencil className="h-4 w-4" />
            Editar
          </Link>

          <button
            type="button"
            disabled={togglePauseMutation.isPending}
            onClick={() => togglePauseMutation.mutate(!monitor.isPaused)}
            className="inline-flex items-center gap-1.5 rounded-xl border border-[var(--border)] bg-[var(--surface)] hover:border-[var(--yuzu)] px-3 py-2 text-sm cursor-pointer disabled:opacity-50"
          >
            <Pause className="h-4 w-4" />
            {monitor.isPaused ? 'Reanudar' : 'Pausar'}
          </button>

          <button
            type="button"
            disabled={deleteMutation.isPending}
            onClick={() => deleteMutation.mutate()}
            aria-label="Eliminar monitor"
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
            : 'Error al ejecutar la comprobación manual.'}
        </div>
      )}

      <section className="grid grid-cols-2 lg:grid-cols-4 gap-4">
        <StatCard
          label="Uptime 24h"
          value={monitor.uptime24hPercent != null ? `${monitor.uptime24hPercent.toFixed(2)} %` : '—'}
        />
        <StatCard
          label="Última latencia"
          value={monitor.lastTotalMs != null ? `${monitor.lastTotalMs} ms` : '—'}
        />
        <StatCard label="Intervalo" value={formatInterval(monitor.intervalSeconds)} />
        <StatCard label="Último check" value={formatLocalDateTime(monitor.lastCheckedAt)} compact />
      </section>

      <div className="grid grid-cols-1 lg:grid-cols-3 gap-6">
        <div className="lg:col-span-2 space-y-6">
          <LatencyBreakdownCard latestCheck={latestCheck} />
          <HourlyLatencyChart
            buckets={buckets}
            hours={hours}
            onChangeHours={setHours}
            isLoading={statsQuery.isLoading}
          />
        </div>

        <div className="space-y-6">
          <section className="rounded-xl border border-[var(--border)] bg-[var(--surface)] p-5 space-y-3">
            <div className="flex items-center justify-between">
              <h2 className="font-semibold text-sm flex items-center gap-2">
                <Lock className="h-4 w-4 text-[var(--yuzu-ink)]" />
                Certificado SSL/TLS
              </h2>
              {monitor.sslDaysRemaining != null && (
                <span
                  className="text-xs font-mono px-2 py-0.5 rounded-full"
                  style={{
                    backgroundColor: sslWarning ? 'var(--degraded-bg)' : 'var(--up-bg)',
                    color: sslWarning ? 'var(--degraded-ink)' : 'var(--up-ink)',
                  }}
                >
                  {monitor.sslDaysRemaining} días
                </span>
              )}
            </div>

            {monitor.sslDaysRemaining == null ? (
              <p className="text-xs text-[var(--ink-muted)]">
                Sin información SSL disponible todavía.
              </p>
            ) : (
              <dl className="space-y-2 text-xs">
                <div className="flex justify-between gap-2">
                  <dt className="text-[var(--ink-subtle)]">Caduca el</dt>
                  <dd className="font-mono text-[var(--ink)]">
                    {formatLocalDate(monitor.sslExpiresAt)}
                  </dd>
                </div>
                <div className="space-y-1">
                  <dt className="text-[var(--ink-subtle)]">Emisor</dt>
                  <dd className="font-mono text-[var(--ink-muted)] break-words">
                    {monitor.sslIssuer ?? '—'}
                  </dd>
                </div>
              </dl>
            )}
          </section>

          <section className="rounded-xl border border-[var(--border)] bg-[var(--surface)] p-5 space-y-3">
            <h2 className="font-semibold text-sm">Aserciones ({monitor.assertions.length})</h2>
            {monitor.assertions.length === 0 ? (
              <p className="text-xs text-[var(--ink-muted)]">Sin aserciones configuradas.</p>
            ) : (
              <ul className="space-y-2">
                {monitor.assertions.map((a) => (
                  <AssertionRow key={a.assertionId} assertion={a} />
                ))}
              </ul>
            )}

            <div className="pt-2 border-t border-[var(--border)] text-xs text-[var(--ink-subtle)] space-y-1">
              <div>
                Cabeceras cifradas:{' '}
                <span className="font-mono text-[var(--ink-muted)]">
                  {monitor.headerNames.length > 0 ? monitor.headerNames.join(', ') : 'Ninguna'}
                </span>
              </div>
              <div>
                Body personalizado:{' '}
                <span className="font-mono text-[var(--ink-muted)]">
                  {monitor.hasBody ? 'Sí (cifrado en reposo)' : 'No'}
                </span>
              </div>
            </div>
          </section>
        </div>
      </div>

      <section className="rounded-xl border border-[var(--border)] bg-[var(--surface)] overflow-hidden">
        <div className="px-5 py-4 border-b border-[var(--border)]">
          <h2 className="font-semibold text-sm">Historial de comprobaciones ({checks.length})</h2>
        </div>

        {checksQuery.isLoading ? (
          <div className="p-6 text-sm text-[var(--ink-muted)]">Cargando historial...</div>
        ) : checks.length === 0 ? (
          <div className="p-6 text-sm text-[var(--ink-muted)]">
            Aún no hay comprobaciones registradas.
          </div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-xs">
              <thead className="border-b border-[var(--border)] uppercase tracking-wider text-[var(--ink-subtle)]">
                <tr>
                  <th className="px-4 py-3 font-medium">Fecha</th>
                  <th className="px-4 py-3 font-medium">Estado</th>
                  <th className="px-4 py-3 font-medium">HTTP</th>
                  <th className="px-4 py-3 font-medium">DNS</th>
                  <th className="px-4 py-3 font-medium">TCP</th>
                  <th className="px-4 py-3 font-medium">TLS</th>
                  <th className="px-4 py-3 font-medium">TTFB</th>
                  <th className="px-4 py-3 font-medium">Total</th>
                  <th className="px-4 py-3 font-medium">Detalle</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-[var(--border)] font-mono">
                {checks.map((c) => {
                  const meta = monitorStatusMeta[c.status];
                  return (
                    <tr key={c.checkResultId} className="hover:bg-[var(--surface-raised)]">
                      <td className="px-4 py-2.5 text-[var(--ink-muted)] whitespace-nowrap">
                        {formatLocalDateTime(c.executedAt)}
                      </td>
                      <td className="px-4 py-2.5">
                        <span
                          className="inline-flex items-center px-2 py-0.5 rounded-full font-sans font-medium"
                          style={{ backgroundColor: meta.bg, color: meta.ink }}
                        >
                          {meta.label}
                        </span>
                      </td>
                      <td className="px-4 py-2.5">{c.httpStatusCode ?? '—'}</td>
                      <td className="px-4 py-2.5 text-[var(--ink-muted)]">
                        {c.dnsMs != null ? `${c.dnsMs} ms` : '—'}
                      </td>
                      <td className="px-4 py-2.5 text-[var(--ink-muted)]">
                        {c.tcpMs != null ? `${c.tcpMs} ms` : '—'}
                      </td>
                      <td className="px-4 py-2.5 text-[var(--ink-muted)]">
                        {c.tlsMs != null ? `${c.tlsMs} ms` : '—'}
                      </td>
                      <td className="px-4 py-2.5 text-[var(--ink-muted)]">
                        {c.ttfbMs != null ? `${c.ttfbMs} ms` : '—'}
                      </td>
                      <td className="px-4 py-2.5 font-semibold">
                        {c.totalMs != null ? `${c.totalMs} ms` : '—'}
                      </td>
                      <td className="px-4 py-2.5 font-sans text-[var(--down-ink)] max-w-xs truncate">
                        {c.errorSummary ?? 'OK'}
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
  const total = latestCheck?.totalMs ?? 0;

  return (
    <section className="rounded-xl border border-[var(--border)] bg-[var(--surface)] p-5 space-y-4">
      <div className="flex items-center justify-between">
        <h2 className="font-semibold text-sm">Desglose de latencia (última comprobación)</h2>
        {latestCheck?.totalMs != null && (
          <span className="font-mono text-xs text-[var(--ink-muted)]">
            Total: <strong className="text-[var(--ink)]">{latestCheck.totalMs} ms</strong>
          </span>
        )}
      </div>

      {!latestCheck || total <= 0 ? (
        <p className="text-xs text-[var(--ink-muted)]">Sin mediciones de fases disponibles.</p>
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

function HourlyLatencyChart({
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
  const maxMs = Math.max(100, ...buckets.map((b) => b.p95TotalMs));

  return (
    <section className="rounded-xl border border-[var(--border)] bg-[var(--surface)] p-5 space-y-4">
      <div className="flex items-center justify-between gap-2">
        <h2 className="font-semibold text-sm">Latencia horaria (media y P95)</h2>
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
          Cargando estadísticas...
        </div>
      ) : buckets.length === 0 ? (
        <div className="h-36 flex items-center justify-center text-xs text-[var(--ink-muted)]">
          Aún no hay estadísticas horarias consolidadas.
        </div>
      ) : (
        <div className="space-y-2">
          <div
            className="h-40 flex items-end gap-1.5 pt-2"
            role="img"
            aria-label="Gráfica de latencia horaria"
          >
            {buckets.map((b) => {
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
                  className="flex-1 h-full flex flex-col justify-end group relative"
                  title={`${formatLocalHour(b.bucketStart)} — Media: ${b.avgTotalMs} ms · P95: ${b.p95TotalMs} ms · Uptime: ${b.uptimePercent.toFixed(1)}%`}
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
            <span>{formatLocalHour(buckets[0].bucketStart)}</span>
            <span>P95 máx: {maxMs} ms</span>
            <span>{formatLocalHour(buckets[buckets.length - 1].bucketStart)}</span>
          </div>
        </div>
      )}
    </section>
  );
}

function AssertionRow({ assertion }: { assertion: MonitorAssertion }) {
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
        {isDown ? 'Caído' : 'Degradado'}
      </span>
    </li>
  );
}
