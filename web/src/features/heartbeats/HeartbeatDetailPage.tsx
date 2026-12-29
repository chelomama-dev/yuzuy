import { useEffect, useState, type ReactNode } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ArrowLeft, Check, Copy, Pause, Pencil, Play, RefreshCw, Trash2 } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { useAuth } from '../../core/auth/AuthContext';
import type { HeartbeatEvent } from '../../core/api/types';
import { formatLocalDateTime } from '../../core/formatters';
import { pingCommand, pingUrl } from './pingExamples';
import { StatusPill } from './StatusPill';
import { useFormatDuration } from './useFormatDuration';

const REFRESH_MS = 15_000;

const buttonClass =
  'inline-flex items-center gap-1.5 rounded-xl border border-[var(--border)] bg-[var(--surface)] hover:border-[var(--yuzu)] px-3 py-2 text-sm cursor-pointer disabled:opacity-50';

export function HeartbeatDetailPage({ teamId }: { teamId: string }) {
  const { t } = useTranslation();
  const formatDuration = useFormatDuration();
  const { monitorId = '' } = useParams();
  const navigate = useNavigate();
  const { apiClient } = useAuth();
  const queryClient = useQueryClient();
  const [confirming, setConfirming] = useState<'rotate' | 'delete' | null>(null);

  const heartbeatQuery = useQuery({
    queryKey: ['heartbeat', teamId, monitorId],
    queryFn: () => apiClient.getHeartbeat(teamId, monitorId),
    enabled: Boolean(teamId && monitorId),
    // Someone setting up a job has this page open to see its ping arrive.
    refetchInterval: REFRESH_MS,
  });
  const heartbeat = heartbeatQuery.data;

  const eventsQuery = useQuery({
    queryKey: ['heartbeat-events', teamId, monitorId],
    queryFn: () => apiClient.getHeartbeatEvents(teamId, monitorId),
    enabled: Boolean(teamId && monitorId),
  });

  const signal = heartbeat && `${heartbeat.lastPingAt} ${heartbeat.status}`;
  useEffect(() => {
    if (!signal) return;
    void queryClient.invalidateQueries({ queryKey: ['heartbeat-events', teamId, monitorId] });
    void queryClient.invalidateQueries({ queryKey: ['heartbeats', teamId] });
  }, [signal, queryClient, teamId, monitorId]);

  const pauseMutation = useMutation({
    mutationFn: (isPaused: boolean) => apiClient.updateHeartbeat(teamId, monitorId, { isPaused }),
    onSuccess: (saved) => {
      queryClient.setQueryData(['heartbeat', teamId, monitorId], saved);
      void queryClient.invalidateQueries({ queryKey: ['incidents', teamId] });
    },
  });

  const rotateMutation = useMutation({
    mutationFn: () => apiClient.rotateHeartbeatToken(teamId, monitorId),
    onSuccess: (saved) => queryClient.setQueryData(['heartbeat', teamId, monitorId], saved),
    onSettled: () => setConfirming(null),
  });

  const deleteMutation = useMutation({
    mutationFn: () => apiClient.deleteHeartbeat(teamId, monitorId),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['heartbeats', teamId] }),
        queryClient.invalidateQueries({ queryKey: ['incidents', teamId] }),
      ]);
      navigate('/heartbeats');
    },
    onError: () => setConfirming(null),
  });

  const back = (
    <Link
      to="/heartbeats"
      className="inline-flex items-center gap-1.5 text-xs text-[var(--ink-muted)] hover:text-[var(--ink)]"
    >
      <ArrowLeft className="h-3.5 w-3.5" />
      {t('heartbeats.back')}
    </Link>
  );

  if (heartbeatQuery.isLoading) {
    return <div className="text-sm text-[var(--ink-muted)]">{t('heartbeats.loading')}</div>;
  }

  if (!heartbeat) {
    return (
      <div className="space-y-4">
        {back}
        <Alert>{t('heartbeats.loadFailed')}</Alert>
      </div>
    );
  }

  const url = heartbeat.pingPath && pingUrl(heartbeat.pingPath);
  const failed = pauseMutation.isError || rotateMutation.isError || deleteMutation.isError;

  return (
    <div className="space-y-4">
      <div className="flex flex-col sm:flex-row sm:items-start justify-between gap-4">
        <div className="space-y-2">
          {back}
          <div className="flex flex-wrap items-center gap-3">
            <h1 className="text-2xl font-bold tracking-tight">{heartbeat.name}</h1>
            <StatusPill status={heartbeat.status} />
          </div>
          {heartbeat.status === 'pending' && (
            <p role="status" className="text-xs text-[var(--ink-muted)]">
              {t('heartbeats.waitingFirstPing')}
            </p>
          )}
        </div>

        <div className="flex flex-wrap items-center gap-2 shrink-0">
          <Link to={`/heartbeats/${monitorId}/edit`} className={buttonClass}>
            <Pencil className="h-4 w-4" />
            {t('common.edit')}
          </Link>
          <button
            type="button"
            disabled={pauseMutation.isPending}
            onClick={() => pauseMutation.mutate(!heartbeat.isPaused)}
            className={buttonClass}
          >
            {heartbeat.isPaused ? <Play className="h-4 w-4" /> : <Pause className="h-4 w-4" />}
            {heartbeat.isPaused ? t('monitorDetail.resume') : t('monitorDetail.pause')}
          </button>
          <button
            type="button"
            onClick={() => setConfirming('delete')}
            aria-label={t('heartbeats.delete')}
            className={buttonClass}
          >
            <Trash2 className="h-4 w-4" />
          </button>
        </div>
      </div>

      {failed && <Alert>{t('heartbeats.actionFailed')}</Alert>}

      {confirming === 'delete' && (
        <Confirm
          text={t('heartbeats.deleteConfirm')}
          action={t('heartbeats.delete')}
          isPending={deleteMutation.isPending}
          onConfirm={() => deleteMutation.mutate()}
          onCancel={() => setConfirming(null)}
        />
      )}

      <section className="grid grid-cols-2 lg:grid-cols-4 gap-3">
        <Stat label={t('heartbeats.period')} value={formatDuration(heartbeat.periodSeconds)} />
        <Stat label={t('heartbeats.grace')} value={formatDuration(heartbeat.graceSeconds)} />
        <Stat label={t('heartbeats.lastPing')} value={formatLocalDateTime(heartbeat.lastPingAt)} />
        <Stat label={t('heartbeats.nextDue')} value={formatLocalDateTime(heartbeat.nextPingDueAt)} />
      </section>

      <section className="rounded-xl border border-[var(--border)] bg-[var(--surface)] p-5 space-y-4">
        <div className="flex items-center justify-between gap-3">
          <h2 className="font-semibold text-sm">{t('heartbeats.setupTitle')}</h2>
          <button type="button" onClick={() => setConfirming('rotate')} className={buttonClass}>
            <RefreshCw className="h-4 w-4" />
            {t('heartbeats.rotate')}
          </button>
        </div>

        {confirming === 'rotate' && (
          <Confirm
            text={t('heartbeats.rotateConfirm')}
            action={t('heartbeats.rotate')}
            isPending={rotateMutation.isPending}
            onConfirm={() => rotateMutation.mutate()}
            onCancel={() => setConfirming(null)}
          />
        )}

        {url ? (
          <>
            <CopyField label={t('heartbeats.pingUrl')} value={url} />
            <CopyField label={t('heartbeats.example')} value={pingCommand(url)} />
            <p className="text-xs text-[var(--ink-subtle)]">{t('heartbeats.setupHint')}</p>
          </>
        ) : (
          <p className="text-sm text-[var(--ink-muted)]">{t('heartbeats.noUrl')}</p>
        )}
      </section>

      <EventsCard events={eventsQuery.data ?? []} isLoading={eventsQuery.isLoading} isError={eventsQuery.isError} />
    </div>
  );
}

function Alert({ children }: { children: ReactNode }) {
  return (
    <div
      role="alert"
      className="rounded-xl border border-[var(--down)] bg-[var(--down-bg)] text-[var(--down-ink)] px-4 py-3 text-sm"
    >
      {children}
    </div>
  );
}

function Confirm({
  text,
  action,
  isPending,
  onConfirm,
  onCancel,
}: {
  text: string;
  action: string;
  isPending: boolean;
  onConfirm: () => void;
  onCancel: () => void;
}) {
  const { t } = useTranslation();
  return (
    <div
      role="alertdialog"
      aria-label={action}
      className="rounded-xl border border-[var(--down)] p-4 flex flex-col sm:flex-row sm:items-center gap-3 justify-between"
    >
      <p className="text-sm">{text}</p>
      <div className="flex gap-2 shrink-0">
        <button type="button" onClick={onCancel} className={buttonClass}>
          {t('common.cancel')}
        </button>
        <button
          type="button"
          disabled={isPending}
          onClick={onConfirm}
          className="rounded-xl bg-[var(--down-bg)] text-[var(--down-ink)] font-semibold px-3 py-2 text-sm cursor-pointer disabled:opacity-50"
        >
          {action}
        </button>
      </div>
    </div>
  );
}

function Stat({ label, value }: { label: string; value: string }) {
  return (
    <div className="rounded-xl border border-[var(--border)] bg-[var(--surface)] p-4">
      <div className="text-xs text-[var(--ink-muted)]">{label}</div>
      <div className="font-mono text-sm font-semibold mt-1.5">{value}</div>
    </div>
  );
}

function CopyField({ label, value }: { label: string; value: string }) {
  const { t } = useTranslation();
  const [copied, setCopied] = useState(false);

  async function copy() {
    try {
      await navigator.clipboard.writeText(value);
      setCopied(true);
      setTimeout(() => setCopied(false), 2000);
    } catch {
      // Clipboard blocked: the text can still be selected.
    }
  }

  return (
    <div className="space-y-1.5">
      <div className="text-xs text-[var(--ink-muted)]">{label}</div>
      <div className="flex items-start gap-2">
        <code className="flex-1 min-w-0 rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] px-3 py-2 font-mono text-xs break-all">
          {value}
        </code>
        <button
          type="button"
          onClick={() => void copy()}
          aria-label={t('heartbeats.copy', { field: label })}
          className={buttonClass}
        >
          {copied ? <Check className="h-4 w-4" /> : <Copy className="h-4 w-4" />}
        </button>
      </div>
    </div>
  );
}

function EventsCard({ events, isLoading, isError }: { events: HeartbeatEvent[]; isLoading: boolean; isError: boolean }) {
  const { t } = useTranslation();
  return (
    <section className="rounded-xl border border-[var(--border)] bg-[var(--surface)] overflow-hidden">
      <h2 className="font-semibold text-sm px-5 py-4 border-b border-[var(--border)]">{t('heartbeats.history')}</h2>
      {isLoading || isError || events.length === 0 ? (
        <p className="p-6 text-sm text-[var(--ink-muted)]">
          {isLoading ? t('checks.loading') : isError ? t('heartbeats.historyFailed') : t('heartbeats.noEvents')}
        </p>
      ) : (
        <ul className="divide-y divide-[var(--border)]">
          {events.map((e) => (
            <li key={e.eventId} className="px-5 py-3 flex flex-wrap items-center gap-x-4 gap-y-1 text-xs">
              <span className="font-mono text-[var(--ink-muted)]">{formatLocalDateTime(e.occurredAt)}</span>
              <StatusPill status={e.status} />
              <span>{e.errorSummary ?? t('heartbeats.pingReceived')}</span>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
