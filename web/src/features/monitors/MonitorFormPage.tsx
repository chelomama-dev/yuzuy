import { useEffect, useState, type FormEvent } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ArrowLeft, Plus, Terminal, Trash2 } from 'lucide-react';
import { useAuth } from '../../core/auth/AuthContext';
import { parseCurlCommand } from '../../core/curlParser';
import { formatInterval } from '../../core/formatters';
import type {
  AssertionInput,
  AssertionOperator,
  AssertionType,
  ProjectSummary,
} from '../../core/api/types';

interface MonitorFormPageProps {
  teamId: string;
  projects: ProjectSummary[];
}

interface HeaderDraft {
  key: string;
  value: string;
}

/** Same options as the mobile form. Five minutes is the free-plan minimum (docs/adr/0006-basic-sql-and-free-plan-limits.md). */
const INTERVAL_OPTIONS = [300, 900, 1800, 3600, 21600, 86400];
const TIMEOUT_OPTIONS = [1000, 3000, 5000, 10000, 15000, 20000, 30000];

/** Keeps a stored value that is not in the preset list selectable when editing. */
function withCurrent(options: number[], current: number): number[] {
  return [...new Set([...options, current])].sort((a, b) => a - b);
}

function formatTimeout(ms: number): string {
  return ms % 1000 === 0 ? `${ms / 1000} s` : `${ms} ms`;
}

const HTTP_METHODS = ['GET', 'POST', 'PUT', 'PATCH', 'DELETE', 'HEAD'];

const ASSERTION_TYPES: Array<{ value: AssertionType; label: string; needsTarget: boolean }> = [
  { value: 'statusCode', label: 'Código HTTP', needsTarget: false },
  { value: 'jsonPath', label: 'JSONPath', needsTarget: true },
  { value: 'regex', label: 'Regex (body)', needsTarget: false },
  { value: 'header', label: 'Cabecera respuesta', needsTarget: true },
  { value: 'maxLatencyMs', label: 'Latencia máx. (ms)', needsTarget: false },
  { value: 'minSslDays', label: 'Días SSL mín.', needsTarget: false },
];

const OPERATORS: Array<{ value: AssertionOperator; label: string }> = [
  { value: 'equals', label: 'Igual a' },
  { value: 'notEquals', label: 'Distinto de' },
  { value: 'contains', label: 'Contiene' },
  { value: 'matches', label: 'Coincide regex' },
  { value: 'lessThanOrEqual', label: '<=' },
  { value: 'greaterThanOrEqual', label: '>=' },
  { value: 'exists', label: 'Existe' },
];

export function MonitorFormPage({ teamId, projects }: MonitorFormPageProps) {
  const { monitorId } = useParams();
  const isEdit = Boolean(monitorId);
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const { apiClient } = useAuth();

  const existingQuery = useQuery({
    queryKey: ['monitor', teamId, monitorId],
    queryFn: () => apiClient.getMonitor(teamId, monitorId!),
    enabled: isEdit && Boolean(teamId && monitorId),
  });

  const [curlInput, setCurlInput] = useState('');
  const [curlError, setCurlError] = useState<string | null>(null);
  const [curlSuccess, setCurlSuccess] = useState(false);

  const [name, setName] = useState('');
  const [projectId, setProjectId] = useState<string>('');
  const [httpMethod, setHttpMethod] = useState('GET');
  const [url, setUrl] = useState('');
  const [intervalSeconds, setIntervalSeconds] = useState(300);
  const [timeoutMs, setTimeoutMs] = useState(10000);
  const [headers, setHeaders] = useState<HeaderDraft[]>([]);
  const [replaceHeaders, setReplaceHeaders] = useState(false);
  const [body, setBody] = useState('');
  const [replaceBody, setReplaceBody] = useState(false);
  const [assertions, setAssertions] = useState<AssertionInput[]>([
    {
      type: 'statusCode',
      target: null,
      operator: 'equals',
      expectedValue: '200',
      severity: 'down',
    },
  ]);

  useEffect(() => {
    if (!existingQuery.data) return;
    const m = existingQuery.data;
    setName(m.name);
    setProjectId(m.projectId ?? '');
    setHttpMethod(m.httpMethod);
    setUrl(m.url);
    setIntervalSeconds(m.intervalSeconds);
    setTimeoutMs(m.timeoutMs);
    setAssertions(
      m.assertions.map((a) => ({
        type: a.type,
        target: a.target,
        operator: a.operator,
        expectedValue: a.expectedValue,
        severity: a.severity,
      })),
    );
  }, [existingQuery.data]);

  const saveMutation = useMutation({
    mutationFn: async () => {
      const cleanHeaders: Record<string, string> = {};
      for (const h of headers) {
        const k = h.key.trim();
        if (k) cleanHeaders[k] = h.value;
      }

      if (isEdit && monitorId) {
        return apiClient.updateMonitor(teamId, monitorId, {
          projectId: projectId || null,
          name: name.trim(),
          url: url.trim(),
          httpMethod,
          intervalSeconds,
          timeoutMs,
          assertions,
          ...(replaceHeaders ? { headers: cleanHeaders } : {}),
          ...(replaceBody ? { body: body || null } : {}),
        });
      }

      return apiClient.createMonitor(teamId, {
        projectId: projectId || null,
        name: name.trim(),
        url: url.trim(),
        httpMethod,
        headers: Object.keys(cleanHeaders).length > 0 ? cleanHeaders : null,
        body: body.trim() ? body : null,
        intervalSeconds,
        timeoutMs,
        assertions,
      });
    },
    onSuccess: async (saved) => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['monitors', teamId] }),
        queryClient.invalidateQueries({ queryKey: ['monitor', teamId, saved.monitorId] }),
      ]);
      navigate(`/monitors/${saved.monitorId}`);
    },
  });

  function handleImportCurl() {
    setCurlError(null);
    setCurlSuccess(false);
    try {
      const parsed = parseCurlCommand(curlInput);
      setHttpMethod(parsed.method);
      setUrl(parsed.url);
      if (!name.trim()) {
        try {
          const parsedUrl = new URL(parsed.url);
          setName(`${parsed.method} ${parsedUrl.hostname}${parsedUrl.pathname}`);
        } catch {
          setName(`${parsed.method} monitor`);
        }
      }
      if (parsed.headers.length > 0) {
        setHeaders(parsed.headers);
        setReplaceHeaders(true);
      }
      if (parsed.body) {
        setBody(parsed.body);
        setReplaceBody(true);
      }
      setCurlSuccess(true);
    } catch (err) {
      setCurlError(err instanceof Error ? err.message : 'No se pudo parsear el comando cURL.');
    }
  }

  function handleSubmit(e: FormEvent) {
    e.preventDefault();
    saveMutation.mutate();
  }

  if (isEdit && existingQuery.isLoading) {
    return <div className="text-sm text-[var(--ink-muted)]">Cargando monitor...</div>;
  }

  return (
    <div className="max-w-3xl space-y-6">
      <div className="space-y-2">
        <Link
          to={isEdit && monitorId ? `/monitors/${monitorId}` : '/monitors'}
          className="inline-flex items-center gap-1.5 text-xs text-[var(--ink-muted)] hover:text-[var(--ink)]"
        >
          <ArrowLeft className="h-3.5 w-3.5" />
          Volver
        </Link>
        <h1 className="text-2xl font-bold tracking-tight">
          {isEdit ? 'Editar monitor' : 'Nuevo monitor'}
        </h1>
      </div>

      <section className="rounded-xl border border-[var(--border)] bg-[var(--surface)] p-5 space-y-3">
        <div className="flex items-center justify-between">
          <h2 className="text-sm font-semibold flex items-center gap-2">
            <Terminal className="h-4 w-4 text-[var(--yuzu-ink)]" />
            Importar desde cURL
          </h2>
          <span className="text-xs text-[var(--ink-subtle)]">Opcional</span>
        </div>
        <textarea
          rows={3}
          value={curlInput}
          onChange={(e) => setCurlInput(e.target.value)}
          placeholder={`curl -X POST https://api.ejemplo.com/health -H "Authorization: Bearer ..." -d '{"ping":true}'`}
          aria-label="Comando cURL"
          className="w-full rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] px-3 py-2 font-mono text-xs text-[var(--ink)] placeholder:text-[var(--ink-subtle)] focus:outline-none focus:border-[var(--yuzu)]"
        />
        <div className="flex items-center justify-between gap-3">
          <button
            type="button"
            onClick={handleImportCurl}
            className="rounded-lg border border-[var(--border)] bg-[var(--surface-raised)] hover:border-[var(--yuzu)] px-3 py-1.5 text-xs font-medium cursor-pointer"
          >
            Importar cURL
          </button>
          {curlError && <span className="text-xs text-[var(--down-ink)]">{curlError}</span>}
          {curlSuccess && (
            <span className="text-xs text-[var(--up-ink)]">
              Comando importado al formulario.
            </span>
          )}
        </div>
      </section>

      <form onSubmit={handleSubmit} className="space-y-6">
        <section className="rounded-xl border border-[var(--border)] bg-[var(--surface)] p-5 space-y-4">
          <h2 className="text-sm font-semibold">Configuración básica</h2>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
            <label className="block space-y-1.5">
              <span className="text-xs text-[var(--ink-muted)]">Nombre</span>
              <input
                type="text"
                required
                maxLength={120}
                value={name}
                onChange={(e) => setName(e.target.value)}
                placeholder="API Pagos /health"
                className="w-full rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] px-3 py-2 text-sm text-[var(--ink)] focus:outline-none focus:border-[var(--yuzu)]"
              />
            </label>

            <label className="block space-y-1.5">
              <span className="text-xs text-[var(--ink-muted)]">Proyecto</span>
              <select
                value={projectId}
                onChange={(e) => setProjectId(e.target.value)}
                className="w-full rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] px-3 py-2 text-sm text-[var(--ink)] focus:outline-none focus:border-[var(--yuzu)]"
              >
                <option value="">Sin proyecto</option>
                {projects.map((p) => (
                  <option key={p.projectId} value={p.projectId}>
                    {p.name}
                  </option>
                ))}
              </select>
            </label>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-4 gap-3">
            <label className="block space-y-1.5">
              <span className="text-xs text-[var(--ink-muted)]">Método</span>
              <select
                value={httpMethod}
                onChange={(e) => setHttpMethod(e.target.value)}
                className="w-full rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] px-3 py-2 text-sm font-mono text-[var(--ink)] focus:outline-none focus:border-[var(--yuzu)]"
              >
                {HTTP_METHODS.map((m) => (
                  <option key={m} value={m}>
                    {m}
                  </option>
                ))}
              </select>
            </label>

            <label className="block space-y-1.5 sm:col-span-3">
              <span className="text-xs text-[var(--ink-muted)]">URL</span>
              <input
                type="url"
                required
                value={url}
                onChange={(e) => setUrl(e.target.value)}
                placeholder="https://api.ejemplo.com/health"
                className="w-full rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] px-3 py-2 text-sm font-mono text-[var(--ink)] focus:outline-none focus:border-[var(--yuzu)]"
              />
            </label>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
            <label className="block space-y-1.5">
              <span className="text-xs text-[var(--ink-muted)]">Intervalo</span>
              <select
                value={intervalSeconds}
                onChange={(e) => setIntervalSeconds(Number(e.target.value))}
                className="w-full rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] px-3 py-2 text-sm text-[var(--ink)] focus:outline-none focus:border-[var(--yuzu)]"
              >
                {withCurrent(INTERVAL_OPTIONS, intervalSeconds).map((value) => (
                  <option key={value} value={value}>
                    {formatInterval(value)}
                  </option>
                ))}
              </select>
              <span className="block text-xs text-[var(--ink-subtle)]">Mínimo 5 min en el plan gratuito</span>
            </label>

            <label className="block space-y-1.5">
              <span className="text-xs text-[var(--ink-muted)]">Tiempo de espera</span>
              <select
                value={timeoutMs}
                onChange={(e) => setTimeoutMs(Number(e.target.value))}
                className="w-full rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] px-3 py-2 text-sm text-[var(--ink)] focus:outline-none focus:border-[var(--yuzu)]"
              >
                {withCurrent(TIMEOUT_OPTIONS, timeoutMs).map((value) => (
                  <option key={value} value={value}>
                    {formatTimeout(value)}
                  </option>
                ))}
              </select>
            </label>
          </div>
        </section>

        <section className="rounded-xl border border-[var(--border)] bg-[var(--surface)] p-5 space-y-4">
          <div className="flex items-center justify-between">
            <div>
              <h2 className="text-sm font-semibold">Cabeceras y Body (cifrados en reposo)</h2>
              {isEdit && existingQuery.data && (
                <p className="text-xs text-[var(--ink-subtle)] mt-0.5">
                  Por seguridad nunca se devuelven en texto plano. Activa reemplazar solo si quieres
                  sobrescribirlos.
                </p>
              )}
            </div>
            <button
              type="button"
              onClick={() => {
                setHeaders((prev) => [...prev, { key: '', value: '' }]);
                setReplaceHeaders(true);
              }}
              className="inline-flex items-center gap-1 rounded-lg border border-[var(--border)] bg-[var(--surface-raised)] px-2.5 py-1 text-xs cursor-pointer"
            >
              <Plus className="h-3.5 w-3.5" />
              Cabecera
            </button>
          </div>

          {headers.map((header, idx) => (
            <div key={idx} className="flex gap-2">
              <input
                type="text"
                placeholder="Authorization"
                value={header.key}
                onChange={(e) => {
                  const next = [...headers];
                  next[idx] = { ...next[idx], key: e.target.value };
                  setHeaders(next);
                  setReplaceHeaders(true);
                }}
                className="flex-1 rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] px-3 py-1.5 text-xs font-mono"
              />
              <input
                type="text"
                placeholder="Bearer ..."
                value={header.value}
                onChange={(e) => {
                  const next = [...headers];
                  next[idx] = { ...next[idx], value: e.target.value };
                  setHeaders(next);
                  setReplaceHeaders(true);
                }}
                className="flex-1 rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] px-3 py-1.5 text-xs font-mono"
              />
              <button
                type="button"
                aria-label="Eliminar cabecera"
                onClick={() => {
                  setHeaders(headers.filter((_, i) => i !== idx));
                  setReplaceHeaders(true);
                }}
                className="p-1.5 rounded-lg border border-[var(--border)] text-[var(--ink-muted)] hover:text-[var(--down-ink)] cursor-pointer"
              >
                <Trash2 className="h-3.5 w-3.5" />
              </button>
            </div>
          ))}

          <label className="block space-y-1.5">
            <span className="text-xs text-[var(--ink-muted)]">Body (opcional)</span>
            <textarea
              rows={3}
              value={body}
              onChange={(e) => {
                setBody(e.target.value);
                setReplaceBody(true);
              }}
              placeholder='{"query":"{ health }"}'
              className="w-full rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] px-3 py-2 font-mono text-xs text-[var(--ink)] focus:outline-none focus:border-[var(--yuzu)]"
            />
          </label>
        </section>

        <section className="rounded-xl border border-[var(--border)] bg-[var(--surface)] p-5 space-y-4">
          <div className="flex items-center justify-between">
            <h2 className="text-sm font-semibold">Aserciones ({assertions.length})</h2>
            <button
              type="button"
              onClick={() =>
                setAssertions((prev) => [
                  ...prev,
                  {
                    type: 'jsonPath',
                    target: '$.status',
                    operator: 'equals',
                    expectedValue: 'ok',
                    severity: 'down',
                  },
                ])
              }
              className="inline-flex items-center gap-1 rounded-lg border border-[var(--border)] bg-[var(--surface-raised)] px-2.5 py-1 text-xs cursor-pointer"
            >
              <Plus className="h-3.5 w-3.5" />
              Aserción
            </button>
          </div>

          <div className="space-y-3">
            {assertions.map((a, idx) => {
              const typeMeta = ASSERTION_TYPES.find((t) => t.value === a.type);
              return (
                <div
                  key={idx}
                  className="grid grid-cols-1 sm:grid-cols-[repeat(10,minmax(0,1fr))_auto_auto] gap-2 items-center rounded-lg border border-[var(--border)] bg-[var(--surface-raised)] p-3"
                >
                  <select
                    aria-label="Tipo de aserción"
                    value={a.type}
                    onChange={(e) => {
                      const nextType = e.target.value as AssertionType;
                      const next = [...assertions];
                      next[idx] = {
                        ...next[idx],
                        type: nextType,
                        target: nextType === 'jsonPath' || nextType === 'header' ? next[idx].target ?? '' : null,
                      };
                      setAssertions(next);
                    }}
                    className="sm:col-span-3 rounded bg-[var(--surface)] border border-[var(--border)] px-2 py-1.5 text-xs"
                  >
                    {ASSERTION_TYPES.map((t) => (
                      <option key={t.value} value={t.value}>
                        {t.label}
                      </option>
                    ))}
                  </select>

                  {typeMeta?.needsTarget && (
                    <input
                      type="text"
                      placeholder={a.type === 'jsonPath' ? '$.status' : 'X-Custom'}
                      value={a.target ?? ''}
                      onChange={(e) => {
                        const next = [...assertions];
                        next[idx] = { ...next[idx], target: e.target.value };
                        setAssertions(next);
                      }}
                      className="sm:col-span-3 rounded bg-[var(--surface)] border border-[var(--border)] px-2 py-1.5 text-xs font-mono"
                    />
                  )}

                  <select
                    aria-label="Operador"
                    value={a.operator}
                    onChange={(e) => {
                      const op = e.target.value as AssertionOperator;
                      const next = [...assertions];
                      next[idx] = {
                        ...next[idx],
                        operator: op,
                        expectedValue: op === 'exists' ? null : next[idx].expectedValue ?? '',
                      };
                      setAssertions(next);
                    }}
                    className={`${typeMeta?.needsTarget ? 'sm:col-span-2' : 'sm:col-span-3'} rounded bg-[var(--surface)] border border-[var(--border)] px-2 py-1.5 text-xs`}
                  >
                    {OPERATORS.map((op) => (
                      <option key={op.value} value={op.value}>
                        {op.label}
                      </option>
                    ))}
                  </select>

                  {a.operator !== 'exists' && (
                    <input
                      type="text"
                      placeholder="Valor esperado"
                      value={a.expectedValue ?? ''}
                      onChange={(e) => {
                        const next = [...assertions];
                        next[idx] = { ...next[idx], expectedValue: e.target.value };
                        setAssertions(next);
                      }}
                      className={`${typeMeta?.needsTarget ? 'sm:col-span-2' : 'sm:col-span-3'} rounded bg-[var(--surface)] border border-[var(--border)] px-2 py-1.5 text-xs font-mono`}
                    />
                  )}

                  <select
                    aria-label="Severidad"
                    value={a.severity}
                    onChange={(e) => {
                      const next = [...assertions];
                      next[idx] = {
                        ...next[idx],
                        severity: e.target.value as 'degraded' | 'down',
                      };
                      setAssertions(next);
                    }}
                    className="sm:col-start-11 sm:w-28 rounded bg-[var(--surface)] border border-[var(--border)] px-2 py-1.5 text-xs"
                  >
                    <option value="down">Caído</option>
                    <option value="degraded">Degradado</option>
                  </select>

                  <button
                    type="button"
                    aria-label="Eliminar aserción"
                    onClick={() => setAssertions(assertions.filter((_, i) => i !== idx))}
                    className="sm:col-start-12 justify-self-end p-1.5 text-[var(--ink-muted)] hover:text-[var(--down-ink)] cursor-pointer"
                  >
                    <Trash2 className="h-3.5 w-3.5" />
                  </button>
                </div>
              );
            })}
          </div>
        </section>

        {saveMutation.isError && (
          <div
            role="alert"
            className="rounded-lg border border-[var(--down)] bg-[var(--down-bg)] text-[var(--down-ink)] px-4 py-3 text-sm"
          >
            {saveMutation.error instanceof Error
              ? saveMutation.error.message
              : 'Error al guardar el monitor.'}
          </div>
        )}

        <div className="flex items-center justify-end gap-3">
          <Link
            to={isEdit && monitorId ? `/monitors/${monitorId}` : '/monitors'}
            className="rounded-xl border border-[var(--border)] px-4 py-2.5 text-sm text-[var(--ink-muted)] hover:text-[var(--ink)]"
          >
            Cancelar
          </Link>
          <button
            type="submit"
            disabled={saveMutation.isPending}
            className="rounded-xl bg-[var(--yuzu)] hover:bg-[var(--yuzu-hover)] text-[var(--on-yuzu)] font-semibold px-5 py-2.5 text-sm disabled:opacity-50 cursor-pointer"
          >
            {saveMutation.isPending
              ? 'Guardando...'
              : isEdit
                ? 'Guardar cambios'
                : 'Crear monitor'}
          </button>
        </div>
      </form>
    </div>
  );
}
