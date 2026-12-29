import { useEffect, useState, type FormEvent } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ArrowLeft } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { useAuth } from '../../core/auth/AuthContext';
import { ApiError } from '../../core/api/client';
import type { ProjectSummary } from '../../core/api/types';
import { toDuration, toSeconds, UNIT_SECONDS, type Duration, type DurationUnit } from './duration';

/** Same limits as the API (FreePlanLimits.cs). */
const PERIOD_LIMITS = { min: 300, max: 31 * 86400 };
const GRACE_LIMITS = { min: 60, max: 7 * 86400 };

const inputClass =
  'w-full rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] px-3 py-2 text-sm text-[var(--ink)] focus:outline-none focus:border-[var(--yuzu)]';

export function HeartbeatFormPage({ teamId, projects }: { teamId: string; projects: ProjectSummary[] }) {
  const { t } = useTranslation();
  const { monitorId } = useParams();
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const { apiClient } = useAuth();

  const existingQuery = useQuery({
    queryKey: ['heartbeat', teamId, monitorId],
    queryFn: () => apiClient.getHeartbeat(teamId, monitorId!),
    enabled: Boolean(teamId && monitorId),
  });

  const [name, setName] = useState('');
  const [projectId, setProjectId] = useState('');
  const [period, setPeriod] = useState<Duration>({ amount: 1, unit: 'days' });
  const [grace, setGrace] = useState<Duration>({ amount: 30, unit: 'minutes' });

  const existing = existingQuery.data;
  useEffect(() => {
    if (!existing) return;
    setName(existing.name);
    setProjectId(existing.projectId ?? '');
    setPeriod(toDuration(existing.periodSeconds));
    setGrace(toDuration(existing.graceSeconds));
  }, [existing]);

  const saveMutation = useMutation({
    mutationFn: () => {
      const payload = {
        projectId: projectId || null,
        name: name.trim(),
        periodSeconds: toSeconds(period),
        graceSeconds: toSeconds(grace),
      };
      return monitorId
        ? apiClient.updateHeartbeat(teamId, monitorId, payload)
        : apiClient.createHeartbeat(teamId, payload);
    },
    onSuccess: async (saved) => {
      queryClient.setQueryData(['heartbeat', teamId, saved.monitorId], saved);
      await queryClient.invalidateQueries({ queryKey: ['heartbeats', teamId] });
      navigate(`/heartbeats/${saved.monitorId}`);
    },
  });

  if (monitorId && existingQuery.isLoading) {
    return <div className="text-sm text-[var(--ink-muted)]">{t('heartbeats.loading')}</div>;
  }

  if (monitorId && !existing) {
    return (
      <div role="alert" className="text-sm text-[var(--down-ink)]">
        {t('heartbeats.loadFailed')}
      </div>
    );
  }

  const backTo = monitorId ? `/heartbeats/${monitorId}` : '/heartbeats';
  // 409 (team limit) and 429 come with a message for people; validation details are for developers.
  const error = saveMutation.error;
  const errorText =
    error instanceof ApiError && (error.status === 409 || error.status === 429)
      ? error.message
      : t('heartbeats.saveFailed');

  function handleSubmit(e: FormEvent) {
    e.preventDefault();
    saveMutation.mutate();
  }

  return (
    <div className="max-w-2xl space-y-6">
      <div className="space-y-2">
        <Link
          to={backTo}
          className="inline-flex items-center gap-1.5 text-xs text-[var(--ink-muted)] hover:text-[var(--ink)]"
        >
          <ArrowLeft className="h-3.5 w-3.5" />
          {t('common.back')}
        </Link>
        <h1 className="text-2xl font-bold tracking-tight">
          {monitorId ? t('heartbeats.editTitle') : t('heartbeats.new')}
        </h1>
      </div>

      <form
        onSubmit={handleSubmit}
        className="rounded-xl border border-[var(--border)] bg-[var(--surface)] p-5 space-y-5"
      >
        <label className="block space-y-1.5">
          <span className="text-xs text-[var(--ink-muted)]">{t('monitorForm.name')}</span>
          <input
            type="text"
            required
            maxLength={120}
            value={name}
            onChange={(e) => setName(e.target.value)}
            placeholder={t('heartbeats.namePlaceholder')}
            className={inputClass}
          />
        </label>

        <label className="block space-y-1.5">
          <span className="text-xs text-[var(--ink-muted)]">{t('monitorForm.project')}</span>
          <select value={projectId} onChange={(e) => setProjectId(e.target.value)} className={inputClass}>
            <option value="">{t('monitorForm.noProject')}</option>
            {projects.map((p) => (
              <option key={p.projectId} value={p.projectId}>
                {p.name}
              </option>
            ))}
          </select>
        </label>

        <DurationField
          label={t('heartbeats.period')}
          hint={t('heartbeats.periodHint')}
          value={period}
          limits={PERIOD_LIMITS}
          onChange={setPeriod}
        />
        <DurationField
          label={t('heartbeats.grace')}
          hint={t('heartbeats.graceHint')}
          value={grace}
          limits={GRACE_LIMITS}
          onChange={setGrace}
        />

        {saveMutation.isError && (
          <div
            role="alert"
            className="rounded-lg border border-[var(--down)] bg-[var(--down-bg)] text-[var(--down-ink)] px-4 py-3 text-sm"
          >
            {errorText}
          </div>
        )}

        <div className="flex items-center justify-end gap-3">
          <Link
            to={backTo}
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
              : monitorId
                ? t('common.saveChanges')
                : t('heartbeats.create')}
          </button>
        </div>
      </form>
    </div>
  );
}

function DurationField({
  label,
  hint,
  value,
  limits,
  onChange,
}: {
  label: string;
  hint: string;
  value: Duration;
  limits: { min: number; max: number };
  onChange: (value: Duration) => void;
}) {
  const { t } = useTranslation();
  const unitSeconds = UNIT_SECONDS[value.unit];
  return (
    <fieldset className="space-y-1.5">
      <legend className="text-xs text-[var(--ink-muted)]">{label}</legend>
      <div className="flex gap-2">
        <input
          type="number"
          required
          aria-label={label}
          step="any"
          min={limits.min / unitSeconds}
          max={limits.max / unitSeconds}
          value={Number.isNaN(value.amount) ? '' : value.amount}
          onChange={(e) => onChange({ ...value, amount: e.target.valueAsNumber })}
          className={`${inputClass} max-w-32 font-mono`}
        />
        <select
          aria-label={t('heartbeats.unitOf', { field: label })}
          value={value.unit}
          onChange={(e) => onChange({ ...value, unit: e.target.value as DurationUnit })}
          className={`${inputClass} max-w-40`}
        >
          {(['minutes', 'hours', 'days'] as const).map((unit) => (
            <option key={unit} value={unit}>
              {t(`heartbeats.units.${unit}`)}
            </option>
          ))}
        </select>
      </div>
      <p className="text-xs text-[var(--ink-subtle)]">{hint}</p>
    </fieldset>
  );
}
