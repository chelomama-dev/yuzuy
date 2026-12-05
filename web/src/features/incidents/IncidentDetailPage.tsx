import { Link, useParams } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertTriangle, ArrowLeft, CheckCircle2 } from 'lucide-react';
import { useAuth } from '../../core/auth/AuthContext';
import type { IncidentSnapshot } from '../../core/api/types';
import { formatLocalDateTime } from '../../core/formatters';

interface IncidentDetailPageProps {
  teamId: string;
}

function tryPrettyJson(body: string): string {
  const trimmed = body.trim();
  if (!trimmed) return '(cuerpo vacío)';
  try {
    return JSON.stringify(JSON.parse(trimmed), null, 2);
  } catch {
    return body;
  }
}

export function IncidentDetailPage({ teamId }: IncidentDetailPageProps) {
  const { incidentId = '' } = useParams();
  const { apiClient } = useAuth();
  const queryClient = useQueryClient();

  const incidentQuery = useQuery({
    queryKey: ['incident', teamId, incidentId],
    queryFn: () => apiClient.getIncident(teamId, incidentId),
    enabled: Boolean(teamId && incidentId),
  });

  const ackMutation = useMutation({
    mutationFn: () => apiClient.acknowledgeIncident(teamId, incidentId),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['incident', teamId, incidentId] }),
        queryClient.invalidateQueries({ queryKey: ['incidents', teamId] }),
      ]);
    },
  });

  if (incidentQuery.isLoading) {
    return <div className="text-sm text-[var(--ink-muted)]">Cargando incidente...</div>;
  }

  if (incidentQuery.isError || !incidentQuery.data) {
    return (
      <div className="space-y-4">
        <Link
          to="/incidents"
          className="inline-flex items-center gap-1.5 text-xs text-[var(--ink-muted)] hover:text-[var(--ink)]"
        >
          <ArrowLeft className="h-3.5 w-3.5" />
          Volver a incidentes
        </Link>
        <div
          role="alert"
          className="rounded-xl border border-[var(--down)] bg-[var(--down-bg)] text-[var(--down-ink)] p-4 text-sm"
        >
          No se pudo cargar este incidente.
        </div>
      </div>
    );
  }

  const incident = incidentQuery.data;
  const isOpen = incident.status === 'open';
  const isDown = incident.severity === 'down';

  return (
    <div className="space-y-6">
      <div className="flex flex-col sm:flex-row sm:items-start justify-between gap-4">
        <div className="space-y-2">
          <Link
            to="/incidents"
            className="inline-flex items-center gap-1.5 text-xs text-[var(--ink-muted)] hover:text-[var(--ink)]"
          >
            <ArrowLeft className="h-3.5 w-3.5" />
            Volver a incidentes
          </Link>

          <div className="flex flex-wrap items-center gap-2.5">
            <h1 className="text-2xl font-bold tracking-tight">{incident.monitorName}</h1>
            <span
              className="inline-flex items-center gap-1 px-2.5 py-0.5 rounded-full text-xs font-medium"
              style={{
                backgroundColor: isOpen
                  ? isDown
                    ? 'var(--down-bg)'
                    : 'var(--degraded-bg)'
                  : 'var(--up-bg)',
                color: isOpen
                  ? isDown
                    ? 'var(--down-ink)'
                    : 'var(--degraded-ink)'
                  : 'var(--up-ink)',
              }}
            >
              {isOpen ? <AlertTriangle className="h-3.5 w-3.5" /> : <CheckCircle2 className="h-3.5 w-3.5" />}
              {isOpen ? (isDown ? 'Abierto · Caído' : 'Abierto · Degradado') : 'Resuelto'}
            </span>
          </div>

          <p className="font-mono text-xs text-[var(--ink-muted)] break-all">
            {incident.monitorUrl}
          </p>
        </div>

        {isOpen && !incident.acknowledgedAt && (
          <button
            type="button"
            disabled={ackMutation.isPending}
            onClick={() => ackMutation.mutate()}
            className="inline-flex items-center gap-2 rounded-xl bg-[var(--yuzu)] hover:bg-[var(--yuzu-hover)] text-[var(--on-yuzu)] font-semibold px-4 py-2.5 text-sm transition-colors disabled:opacity-50 cursor-pointer shrink-0"
          >
            <CheckCircle2 className="h-4 w-4" />
            {ackMutation.isPending ? 'Reconociendo...' : 'Reconocer incidente'}
          </button>
        )}
      </div>

      {ackMutation.isError && (
        <div
          role="alert"
          className="rounded-lg border border-[var(--down)] bg-[var(--down-bg)] text-[var(--down-ink)] px-4 py-3 text-sm"
        >
          {ackMutation.error instanceof Error
            ? ackMutation.error.message
            : 'No se pudo reconocer el incidente.'}
        </div>
      )}

      <section className="rounded-xl border border-[var(--border)] bg-[var(--surface)] p-5 grid grid-cols-1 md:grid-cols-3 gap-4 text-xs">
        <div>
          <div className="text-[var(--ink-subtle)]">Resumen del fallo</div>
          <div className="font-medium text-sm text-[var(--ink)] mt-1">
            {incident.errorSummary ?? 'Sin detalle de error'}
          </div>
        </div>
        <div>
          <div className="text-[var(--ink-subtle)]">Línea temporal</div>
          <div className="font-mono text-[var(--ink-muted)] mt-1 space-y-0.5">
            <div>Inicio: {formatLocalDateTime(incident.startedAt)}</div>
            <div>Resuelto: {formatLocalDateTime(incident.resolvedAt)}</div>
          </div>
        </div>
        <div>
          <div className="text-[var(--ink-subtle)]">Reconocimiento</div>
          <div className="mt-1 text-[var(--ink)]">
            {incident.acknowledgedAt ? (
              <span>
                Reconocido por{' '}
                <strong>{incident.acknowledgedBy?.displayName ?? 'Miembro del equipo'}</strong> (
                {formatLocalDateTime(incident.acknowledgedAt)})
              </span>
            ) : (
              <span className="text-[var(--ink-muted)]">Pendiente de reconocer</span>
            )}
          </div>
        </div>
      </section>

      <section className="space-y-3">
        <h2 className="text-sm font-semibold">Diff de respuesta (última OK vs fallo)</h2>
        <div className="grid grid-cols-1 lg:grid-cols-2 gap-4">
          <SnapshotPanel
            title="Última respuesta OK"
            tone="ok"
            snapshot={incident.lastOkSnapshot}
          />
          <SnapshotPanel
            title="Respuesta fallida"
            tone="fail"
            snapshot={incident.failureSnapshot}
          />
        </div>
      </section>
    </div>
  );
}

function SnapshotPanel({
  title,
  tone,
  snapshot,
}: {
  title: string;
  tone: 'ok' | 'fail';
  snapshot: IncidentSnapshot | null;
}) {
  const headerBg = tone === 'ok' ? 'var(--up-bg)' : 'var(--down-bg)';
  const headerInk = tone === 'ok' ? 'var(--up-ink)' : 'var(--down-ink)';

  return (
    <div className="rounded-xl border border-[var(--border)] bg-[var(--surface)] overflow-hidden flex flex-col">
      <div
        className="px-4 py-3 flex items-center justify-between text-xs font-semibold"
        style={{ backgroundColor: headerBg, color: headerInk }}
      >
        <span>{title}</span>
        {snapshot && (
          <span className="font-mono">
            HTTP {snapshot.httpStatusCode ?? 'N/A'} · {formatLocalDateTime(snapshot.capturedAt)}
          </span>
        )}
      </div>

      {!snapshot ? (
        <div className="p-5 text-xs text-[var(--ink-muted)]">
          No hay snapshot disponible (error antes de recibir respuesta HTTP o sin OK previo).
        </div>
      ) : (
        <div className="p-4 space-y-4 flex-1">
          <div>
            <div className="text-[11px] uppercase tracking-wider text-[var(--ink-subtle)] mb-1.5">
              Cabeceras de respuesta
            </div>
            {Object.keys(snapshot.headers).length === 0 ? (
              <div className="text-xs text-[var(--ink-muted)]">(ninguna)</div>
            ) : (
              <dl className="rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] p-3 font-mono text-xs space-y-1">
                {Object.entries(snapshot.headers).map(([k, v]) => (
                  <div key={k} className="break-all">
                    <span className="text-[var(--ink-subtle)]">{k}:</span>{' '}
                    <span className="text-[var(--ink)]">{v}</span>
                  </div>
                ))}
              </dl>
            )}
          </div>

          <div>
            <div className="flex items-center justify-between text-[11px] uppercase tracking-wider text-[var(--ink-subtle)] mb-1.5">
              <span>Cuerpo de respuesta</span>
              {snapshot.bodyTruncated && (
                <span className="text-[var(--degraded-ink)]">Truncado a 16 KiB</span>
              )}
            </div>
            <pre className="rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] p-3 font-mono text-xs text-[var(--ink)] overflow-x-auto max-h-80">
              {tryPrettyJson(snapshot.body)}
            </pre>
          </div>
        </div>
      )}
    </div>
  );
}
