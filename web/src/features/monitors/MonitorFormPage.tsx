import { useEffect, useState, type FormEvent } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ArrowLeft, Plus, Terminal, Trash2 } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { useAuth } from '../../core/auth/AuthContext';
import { parseCurlCommand } from '../../core/curlParser';
import { isNewServer } from '../../core/isNewServer';
import { formatInterval } from '../../core/formatters';
import { ApiError } from '../../core/api/client';
import type {
  AssertionInput,
  AssertionOperator,
  AssertionType,
  ProjectSummary,
} from '../../core/api/types';
import {
  ASSERTION_TYPES,
  assertionDefaults,
  emptyAssertion,
  hasErrors,
  needsTarget,
  operatorsFor,
  saveErrorMessage,
  serverAssertionErrors,
  validateAssertion,
  type AssertionDraft,
  type AssertionErrors,
} from './assertionRules';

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

export function MonitorFormPage({ teamId, projects }: MonitorFormPageProps) {
  const { t } = useTranslation();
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
  const [assertions, setAssertions] = useState<AssertionDraft[]>([assertionDefaults('statusCode')]);
  const [assertionErrors, setAssertionErrors] = useState<Record<number, AssertionErrors>>({});

  const saved = existingQuery.data;
  const losesSecrets =
    saved !== undefined &&
    ((saved.headerNames.length > 0 && !replaceHeaders) || (saved.hasBody && !replaceBody)) &&
    isNewServer(saved.url, url);

  /** Replaces one row and forgets its errors, so a fixed field stops showing red. */
  function updateAssertion(idx: number, next: AssertionDraft) {
    setAssertions((prev) => prev.map((a, i) => (i === idx ? next : a)));
    setAssertionErrors((prev) => {
      const { [idx]: _fixed, ...rest } = prev;
      return rest;
    });
  }

  useEffect(() => {
    if (!existingQuery.data) return;
    const m = existingQuery.data;
    setName(m.name);
    setProjectId(m.projectId ?? '');
    setHttpMethod(m.httpMethod);
    setUrl(m.url);
    setIntervalSeconds(m.intervalSeconds);
    setTimeoutMs(m.timeoutMs);
    setAssertionErrors({});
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
          assertions: assertions as AssertionInput[],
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
        assertions: assertions as AssertionInput[],
      });
    },
    onSuccess: async (saved) => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['monitors', teamId] }),
        queryClient.invalidateQueries({ queryKey: ['monitor', teamId, saved.monitorId] }),
      ]);
      navigate(`/monitors/${saved.monitorId}`);
    },
    onError: (error) => {
      if (error instanceof ApiError) setAssertionErrors(serverAssertionErrors(error.problem?.errors));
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
      setCurlError(err instanceof Error ? err.message : t('curl.parseFailed'));
    }
  }

  function handleSubmit(e: FormEvent) {
    e.preventDefault();
    const errors: Record<number, AssertionErrors> = {};
    assertions.forEach((a, idx) => {
      const rowErrors = validateAssertion(a);
      if (hasErrors(rowErrors)) errors[idx] = rowErrors;
    });
    setAssertionErrors(errors);
    if (Object.keys(errors).length > 0) {
      saveMutation.reset();
      document.getElementById(`assertion-${Object.keys(errors)[0]}`)?.scrollIntoView?.({ block: 'center' });
      return;
    }
    saveMutation.mutate();
  }

  if (isEdit && existingQuery.isLoading) {
    return <div className="text-sm text-[var(--ink-muted)]">{t('monitorForm.loading')}</div>;
  }

  return (
    <div className="max-w-3xl space-y-6">
      <div className="space-y-2">
        <Link
          to={isEdit && monitorId ? `/monitors/${monitorId}` : '/monitors'}
          className="inline-flex items-center gap-1.5 text-xs text-[var(--ink-muted)] hover:text-[var(--ink)]"
        >
          <ArrowLeft className="h-3.5 w-3.5" />
          {t('common.back')}
        </Link>
        <h1 className="text-2xl font-bold tracking-tight">
          {isEdit ? t('monitorForm.editTitle') : t('monitors.new')}
        </h1>
      </div>

      <section className="rounded-xl border border-[var(--border)] bg-[var(--surface)] p-5 space-y-3">
        <div className="flex items-center justify-between">
          <h2 className="text-sm font-semibold flex items-center gap-2">
            <Terminal className="h-4 w-4 text-[var(--yuzu-ink)]" />
            {t('curl.importTitle')}
          </h2>
          <span className="text-xs text-[var(--ink-subtle)]">{t('common.optional')}</span>
        </div>
        <textarea
          rows={3}
          value={curlInput}
          onChange={(e) => setCurlInput(e.target.value)}
          placeholder={`curl -X POST https://api.example.com/health -H "Authorization: Bearer ..." -d '{"ping":true}'`}
          aria-label={t('curl.command')}
          className="w-full rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] px-3 py-2 font-mono text-xs text-[var(--ink)] placeholder:text-[var(--ink-subtle)] focus:outline-none focus:border-[var(--yuzu)]"
        />
        <div className="flex items-center justify-between gap-3">
          <button
            type="button"
            onClick={handleImportCurl}
            className="rounded-lg border border-[var(--border)] bg-[var(--surface-raised)] hover:border-[var(--yuzu)] px-3 py-1.5 text-xs font-medium cursor-pointer"
          >
            {t('curl.import')}
          </button>
          {curlError && <span className="text-xs text-[var(--down-ink)]">{curlError}</span>}
          {curlSuccess && (
            <span className="text-xs text-[var(--up-ink)]">
              {t('curl.imported')}
            </span>
          )}
        </div>
      </section>

      <form onSubmit={handleSubmit} className="space-y-6">
        <section className="rounded-xl border border-[var(--border)] bg-[var(--surface)] p-5 space-y-4">
          <h2 className="text-sm font-semibold">{t('monitorForm.basics')}</h2>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
            <label className="block space-y-1.5">
              <span className="text-xs text-[var(--ink-muted)]">{t('monitorForm.name')}</span>
              <input
                type="text"
                required
                maxLength={120}
                value={name}
                onChange={(e) => setName(e.target.value)}
                placeholder={t('monitorForm.namePlaceholder')}
                className="w-full rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] px-3 py-2 text-sm text-[var(--ink)] focus:outline-none focus:border-[var(--yuzu)]"
              />
            </label>

            <label className="block space-y-1.5">
              <span className="text-xs text-[var(--ink-muted)]">{t('monitorForm.project')}</span>
              <select
                value={projectId}
                onChange={(e) => setProjectId(e.target.value)}
                className="w-full rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] px-3 py-2 text-sm text-[var(--ink)] focus:outline-none focus:border-[var(--yuzu)]"
              >
                <option value="">{t('monitorForm.noProject')}</option>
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
              <span className="text-xs text-[var(--ink-muted)]">{t('monitorForm.method')}</span>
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
                placeholder="https://api.example.com/health"
                className="w-full rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] px-3 py-2 text-sm font-mono text-[var(--ink)] focus:outline-none focus:border-[var(--yuzu)]"
              />
            </label>
          </div>
          {losesSecrets && (
            <p role="status" className="text-xs text-[var(--degraded-ink)]">
              {t('monitorForm.newServerNotice')}
            </p>
          )}

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
            <label className="block space-y-1.5">
              <span className="text-xs text-[var(--ink-muted)]">{t('monitorForm.interval')}</span>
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
            </label>

            <label className="block space-y-1.5">
              <span className="text-xs text-[var(--ink-muted)]">{t('monitorForm.timeout')}</span>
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
              <h2 className="text-sm font-semibold">{t('monitorForm.secretsTitle')}</h2>
              {isEdit && existingQuery.data && (
                <p className="text-xs text-[var(--ink-subtle)] mt-0.5">
                  {t('monitorForm.secretsHint')}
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
              {t('monitorForm.addHeader')}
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
                aria-label={t('monitorForm.removeHeader')}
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
            <span className="text-xs text-[var(--ink-muted)]">{t('monitorForm.bodyOptional')}</span>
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
            <h2 className="text-sm font-semibold">{t('monitorForm.assertions', { count: assertions.length })}</h2>
            <button
              type="button"
              onClick={() => setAssertions((prev) => [...prev, emptyAssertion()])}
              className="inline-flex items-center gap-1 rounded-lg border border-[var(--border)] bg-[var(--surface-raised)] px-2.5 py-1 text-xs cursor-pointer"
            >
              <Plus className="h-3.5 w-3.5" />
              {t('monitorForm.addAssertion')}
            </button>
          </div>

          <div className="space-y-3">
            {assertions.map((a, idx) => {
              const errors = assertionErrors[idx] ?? {};
              const operators = operatorsFor(a.type);
              const field = (name: keyof AssertionErrors) =>
                `rounded bg-[var(--surface)] border px-2 py-1.5 text-xs ${
                  errors[name] ? 'border-[var(--down)]' : 'border-[var(--border)]'
                }`;
              const describedBy = hasErrors(errors) ? `assertion-${idx}-errors` : undefined;
              return (
                <div
                  key={idx}
                  id={`assertion-${idx}`}
                  className={`space-y-2 rounded-lg border bg-[var(--surface-raised)] p-3 ${
                    hasErrors(errors) ? 'border-[var(--down)]' : 'border-[var(--border)]'
                  }`}
                >
                  <div className="grid grid-cols-1 sm:grid-cols-[repeat(10,minmax(0,1fr))_auto_auto] gap-2 items-center">
                    <select
                      aria-label={t('monitorForm.assertionType')}
                      aria-invalid={Boolean(errors.type)}
                      aria-describedby={describedBy}
                      value={a.type}
                      onChange={(e) =>
                        updateAssertion(idx, assertionDefaults(e.target.value as AssertionType))
                      }
                      className={`sm:col-span-3 ${field('type')}`}
                    >
                      <option value="" disabled>
                        {t('monitorForm.pickType')}
                      </option>
                      {ASSERTION_TYPES.map((type) => (
                        <option key={type} value={type}>
                          {t(`assertions.types.${type}`)}
                        </option>
                      ))}
                    </select>

                    {needsTarget(a.type) && (
                      <input
                        type="text"
                        aria-label={
                          a.type === 'jsonPath' ? t('monitorForm.jsonPathExpression') : t('monitorForm.headerName')
                        }
                        aria-invalid={Boolean(errors.target)}
                        aria-describedby={describedBy}
                        placeholder={a.type === 'jsonPath' ? '$.status' : 'Content-Type'}
                        value={a.target ?? ''}
                        onChange={(e) => updateAssertion(idx, { ...a, target: e.target.value })}
                        className={`sm:col-span-3 font-mono ${field('target')}`}
                      />
                    )}

                    {a.type !== '' && (
                      <select
                        aria-label={t('monitorForm.operator')}
                        aria-invalid={Boolean(errors.operator)}
                        aria-describedby={describedBy}
                        value={a.operator}
                        disabled={operators.length === 1}
                        onChange={(e) => {
                          const op = e.target.value as AssertionOperator;
                          updateAssertion(idx, {
                            ...a,
                            operator: op,
                            expectedValue: op === 'exists' ? null : a.expectedValue ?? '',
                          });
                        }}
                        className={`${needsTarget(a.type) ? 'sm:col-span-2' : 'sm:col-span-3'} ${field('operator')}`}
                      >
                        {operators.map((op) => (
                          <option key={op} value={op}>
                            {t(`assertions.operators.${op}`)}
                          </option>
                        ))}
                      </select>
                    )}

                    {a.type !== '' && a.operator !== 'exists' && (
                      <input
                        type="text"
                        aria-label={t('monitorForm.expectedValue')}
                        aria-invalid={Boolean(errors.expectedValue)}
                        aria-describedby={describedBy}
                        inputMode={
                          a.type === 'statusCode' || a.type === 'maxLatencyMs' || a.type === 'minSslDays'
                            ? 'numeric'
                            : undefined
                        }
                        placeholder={t('monitorForm.expectedValue')}
                        value={a.expectedValue ?? ''}
                        onChange={(e) => updateAssertion(idx, { ...a, expectedValue: e.target.value })}
                        className={`${needsTarget(a.type) ? 'sm:col-span-2' : 'sm:col-span-3'} font-mono ${field('expectedValue')}`}
                      />
                    )}

                    <select
                      aria-label={t('monitorForm.severity')}
                      value={a.severity}
                      onChange={(e) =>
                        updateAssertion(idx, { ...a, severity: e.target.value as 'degraded' | 'down' })
                      }
                      className="sm:col-start-11 sm:w-28 rounded bg-[var(--surface)] border border-[var(--border)] px-2 py-1.5 text-xs"
                    >
                      <option value="down">{t('status.down')}</option>
                      <option value="degraded">{t('status.degraded')}</option>
                    </select>

                    <button
                      type="button"
                      aria-label={t('monitorForm.removeAssertion')}
                      onClick={() => {
                        setAssertions(assertions.filter((_, i) => i !== idx));
                        setAssertionErrors({});
                      }}
                      className="sm:col-start-12 justify-self-end p-1.5 text-[var(--ink-muted)] hover:text-[var(--down-ink)] cursor-pointer"
                    >
                      <Trash2 className="h-3.5 w-3.5" />
                    </button>
                  </div>

                  {hasErrors(errors) && (
                    <ul id={`assertion-${idx}-errors`} className="space-y-0.5 text-xs text-[var(--down-ink)]">
                      {(['type', 'target', 'operator', 'expectedValue'] as const).map(
                        (name) => errors[name] && <li key={name}>{errors[name]}</li>,
                      )}
                    </ul>
                  )}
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
            {saveMutation.error instanceof ApiError
              ? saveErrorMessage(
                  saveMutation.error.status,
                  saveMutation.error.problem?.errors,
                  saveMutation.error.problem?.detail,
                )
              : saveErrorMessage(undefined)}
          </div>
        )}

        <div className="flex items-center justify-end gap-3">
          <Link
            to={isEdit && monitorId ? `/monitors/${monitorId}` : '/monitors'}
            className="rounded-xl border border-[var(--border)] px-4 py-2.5 text-sm text-[var(--ink-muted)] hover:text-[var(--ink)]"
          >
            {t('common.cancel')}
          </Link>
          <button
            type="submit"
            disabled={saveMutation.isPending}
            className="rounded-xl bg-[var(--yuzu)] hover:bg-[var(--yuzu-hover)] text-[var(--on-yuzu)] font-semibold px-5 py-2.5 text-sm disabled:opacity-50 cursor-pointer"
          >
            {saveMutation.isPending
              ? t('common.saving')
              : isEdit
                ? t('common.saveChanges')
                : t('monitorForm.create')}
          </button>
        </div>
      </form>
    </div>
  );
}
