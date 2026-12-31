import { useState, type FormEvent, type ReactNode } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Check, Copy } from 'lucide-react';
import type { TFunction } from 'i18next';
import { useTranslation } from 'react-i18next';
import { useAuth } from '../../core/auth/AuthContext';
import { ApiError } from '../../core/api/client';
import type { AlertChannel, AlertChannelKind, CreatedAlertChannel } from '../../core/api/types';
import { formatLocalDateTime } from '../../core/formatters';
import { currentLanguage, LANGUAGES, type Language } from '../../i18n';

const KINDS: AlertChannelKind[] = ['discord', 'slack', 'webhook'];

const URL_PLACEHOLDERS: Record<AlertChannelKind, string> = {
  discord: 'https://discord.com/api/webhooks/...',
  slack: 'https://hooks.slack.com/services/...',
  webhook: 'https://example.com/yuzuy',
};

const inputClass =
  'w-full rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] px-3 py-2 text-sm text-[var(--ink)] focus:outline-none focus:border-[var(--yuzu)]';
const buttonClass =
  'rounded-xl border border-[var(--border)] px-3 py-2 text-sm text-[var(--ink-muted)] hover:text-[var(--ink)] cursor-pointer';

/** 409 (limit) and 429 come with a message for people; other details are for developers. */
function messageForPeople(error: unknown): string | null {
  return error instanceof ApiError && (error.status === 409 || error.status === 429) ? error.message : null;
}

const ERROR_CODES = ['blocked_address', 'connection', 'timeout', 'tls', 'unreadable'] as const;

/** `HTTP 404` reads the same in any language; the rest are codes (ChannelErrors in the API). */
function describeError(error: string | null, t: TFunction): string {
  const code = ERROR_CODES.find((c) => c === error);
  return code ? t(`alertChannels.errors.${code}`) : (error ?? '');
}

export function AlertChannelsPage({
  teamId,
  teamName,
  isAdmin,
}: {
  teamId: string;
  teamName: string;
  isAdmin: boolean;
}) {
  const { t } = useTranslation();
  const { apiClient } = useAuth();
  const queryClient = useQueryClient();
  // A list: adding another webhook must not hide a secret that hasn't been saved yet.
  const [withSecret, setWithSecret] = useState<CreatedAlertChannel[]>([]);
  const [deleting, setDeleting] = useState<AlertChannel | null>(null);

  const channelsQuery = useQuery({
    queryKey: ['alert-channels', teamId],
    queryFn: () => apiClient.getAlertChannels(teamId),
    enabled: Boolean(teamId),
  });
  const refresh = () => queryClient.invalidateQueries({ queryKey: ['alert-channels', teamId] });

  const dismissSecret = (channelId: string) =>
    setWithSecret((all) => all.filter((c) => c.channel.channelId !== channelId));

  const testMutation = useMutation({
    mutationFn: (channel: AlertChannel) => apiClient.testAlertChannel(teamId, channel.channelId),
    onSettled: refresh,
  });

  const deleteMutation = useMutation({
    mutationFn: (channelId: string) => apiClient.deleteAlertChannel(teamId, channelId),
    onSuccess: async (_result, channelId) => {
      dismissSecret(channelId);
      testMutation.reset();
      await refresh();
    },
    onSettled: () => setDeleting(null),
  });

  const channels = channelsQuery.data ?? [];
  const tested = testMutation.variables?.name;

  return (
    <div className="max-w-3xl space-y-6">
      <div className="space-y-2">
        <h1 className="text-2xl font-bold tracking-tight">{t('alertChannels.title')}</h1>
        <p className="text-sm text-[var(--ink-muted)]">{t('alertChannels.intro', { team: teamName })}</p>
      </div>

      {withSecret.map(({ channel, signingSecret }) => (
        <SigningSecret
          key={channel.channelId}
          name={channel.name}
          secret={signingSecret ?? ''}
          onDone={() => dismissSecret(channel.channelId)}
        />
      ))}

      {isAdmin ? (
        <NewChannel
          teamId={teamId}
          onCreated={async (created) => {
            if (created.signingSecret) setWithSecret((all) => [...all, created]);
            await refresh();
          }}
        />
      ) : (
        <p className="text-sm text-[var(--ink-muted)]">{t('alertChannels.adminsOnly')}</p>
      )}

      <section className="rounded-xl border border-[var(--border)] bg-[var(--surface)] overflow-hidden">
        <h2 className="font-semibold text-sm px-5 py-4 border-b border-[var(--border)]">
          {t('alertChannels.list', { count: channels.length })}
        </h2>
        {testMutation.isSuccess && testMutation.data.delivered && (
          <p role="status" className="px-5 pt-4 text-sm">
            {t('alertChannels.testDelivered', { name: tested })}
          </p>
        )}
        {testMutation.isSuccess && !testMutation.data.delivered && (
          <div className="p-4">
            <Alert>{t('alertChannels.testFailed', { name: tested, error: describeError(testMutation.data.error, t) })}</Alert>
          </div>
        )}
        {testMutation.isError && (
          <div className="p-4">
            <Alert>{messageForPeople(testMutation.error) ?? t('alertChannels.testNotSent')}</Alert>
          </div>
        )}
        {deleteMutation.isError && (
          <div className="p-4">
            <Alert>{t('alertChannels.deleteFailed')}</Alert>
          </div>
        )}
        {deleting && (
          <div
            role="alertdialog"
            aria-label={t('alertChannels.delete', { name: deleting.name })}
            className="m-4 rounded-xl border border-[var(--down)] p-4 flex flex-col sm:flex-row sm:items-center gap-3 justify-between"
          >
            <p className="text-sm">{t('alertChannels.deleteConfirm', { name: deleting.name })}</p>
            <div className="flex gap-2 shrink-0">
              <button type="button" onClick={() => setDeleting(null)} className={buttonClass}>
                {t('common.cancel')}
              </button>
              <button
                type="button"
                disabled={deleteMutation.isPending}
                onClick={() => deleteMutation.mutate(deleting.channelId)}
                className="rounded-xl bg-[var(--down-bg)] text-[var(--down-ink)] font-semibold px-3 py-2 text-sm cursor-pointer disabled:opacity-50"
              >
                {t('alertChannels.deleteAction')}
              </button>
            </div>
          </div>
        )}
        {channels.length === 0 ? (
          <p className="p-6 text-sm text-[var(--ink-muted)]">
            {channelsQuery.isError
              ? t('alertChannels.loadFailed')
              : channelsQuery.isSuccess
                ? t('alertChannels.empty')
                : t('alertChannels.loading')}
          </p>
        ) : (
          <ul className="divide-y divide-[var(--border)]">
            {channels.map((channel) => (
              <li key={channel.channelId} className="px-5 py-3 flex items-center justify-between gap-4">
                <div className="min-w-0 space-y-1">
                  <div className="text-sm font-medium break-words">
                    {channel.name}{' '}
                    <span className="ml-1 text-xs font-mono px-2 py-0.5 rounded bg-[var(--surface-raised)] border border-[var(--border)]">
                      {t(`alertChannels.kinds.${channel.kind}`)}
                    </span>
                    {channel.isDisabled && (
                      <span className="ml-1 text-xs px-2 py-0.5 rounded bg-[var(--down-bg)] text-[var(--down-ink)]">
                        {t('alertChannels.disabled')}
                      </span>
                    )}
                  </div>
                  <div className="text-xs text-[var(--ink-muted)] break-words">
                    {channel.host}
                    {' · '}
                    {channel.lastSentAt
                      ? t('alertChannels.lastSent', { date: formatLocalDateTime(channel.lastSentAt) })
                      : t('alertChannels.neverSent')}
                  </div>
                  {channel.lastError && (
                    <div className="text-xs text-[var(--down-ink)]">
                      {t(channel.isDisabled ? 'alertChannels.disabledHint' : 'alertChannels.lastError', {
                        error: describeError(channel.lastError, t),
                      })}
                    </div>
                  )}
                </div>
                {isAdmin && (
                  <div className="flex gap-4 shrink-0">
                    <button
                      type="button"
                      disabled={testMutation.isPending}
                      onClick={() => testMutation.mutate(channel)}
                      aria-label={t('alertChannels.test', { name: channel.name })}
                      className="text-xs text-[var(--ink-muted)] hover:text-[var(--ink)] hover:underline cursor-pointer disabled:opacity-50"
                    >
                      {t('alertChannels.testAction')}
                    </button>
                    <button
                      type="button"
                      onClick={() => setDeleting(channel)}
                      aria-label={t('alertChannels.delete', { name: channel.name })}
                      className="text-xs text-[var(--down-ink)] hover:underline cursor-pointer"
                    >
                      {t('alertChannels.deleteAction')}
                    </button>
                  </div>
                )}
              </li>
            ))}
          </ul>
        )}
      </section>
    </div>
  );
}

function NewChannel({
  teamId,
  onCreated,
}: {
  teamId: string;
  onCreated: (created: CreatedAlertChannel) => Promise<void>;
}) {
  const { t } = useTranslation();
  const { apiClient } = useAuth();
  const [kind, setKind] = useState<AlertChannelKind>('discord');
  const [name, setName] = useState('');
  const [url, setUrl] = useState('');
  const [language, setLanguage] = useState<Language>(currentLanguage());

  const createMutation = useMutation({
    mutationFn: () => apiClient.createAlertChannel(teamId, { kind, name: name.trim(), url: url.trim(), language }),
    onSuccess: async (created) => {
      setName('');
      setUrl('');
      await onCreated(created);
    },
  });

  function handleSubmit(e: FormEvent) {
    e.preventDefault();
    // `required` accepts spaces.
    if (!name.trim()) {
      setName('');
      return;
    }
    createMutation.mutate();
  }

  const error = createMutation.error;

  return (
    <form
      onSubmit={handleSubmit}
      className="rounded-xl border border-[var(--border)] bg-[var(--surface)] p-5 space-y-4"
    >
      <h2 className="font-semibold text-sm">{t('alertChannels.new')}</h2>
      <div className="grid sm:grid-cols-2 gap-4">
        <label className="block space-y-1.5">
          <span className="text-xs text-[var(--ink-muted)]">{t('alertChannels.kind')}</span>
          <select
            value={kind}
            onChange={(e) => {
              setKind(e.target.value as AlertChannelKind);
              createMutation.reset();
            }}
            className={inputClass}
          >
            {KINDS.map((k) => (
              <option key={k} value={k}>
                {t(`alertChannels.kinds.${k}`)}
              </option>
            ))}
          </select>
        </label>
        <label className="block space-y-1.5">
          <span className="text-xs text-[var(--ink-muted)]">{t('alertChannels.language')}</span>
          <select value={language} onChange={(e) => setLanguage(e.target.value as Language)} className={inputClass}>
            {LANGUAGES.map((lang) => (
              <option key={lang} value={lang}>
                {t(`languages.${lang}`)}
              </option>
            ))}
          </select>
        </label>
      </div>
      <label className="block space-y-1.5">
        <span className="text-xs text-[var(--ink-muted)]">{t('alertChannels.name')}</span>
        <input
          type="text"
          required
          maxLength={80}
          value={name}
          onChange={(e) => setName(e.target.value)}
          placeholder={t('alertChannels.namePlaceholder')}
          className={inputClass}
        />
      </label>
      <div className="space-y-1.5">
        <label className="block space-y-1.5">
          <span className="text-xs text-[var(--ink-muted)]">{t('alertChannels.url')}</span>
          <input
            type="url"
            required
            maxLength={2048}
            autoComplete="off"
            value={url}
            onChange={(e) => setUrl(e.target.value)}
            placeholder={URL_PLACEHOLDERS[kind]}
            className={inputClass}
          />
        </label>
        <p className="text-xs text-[var(--ink-subtle)]">
          {t(`alertChannels.urlHints.${kind}`)} {t('alertChannels.urlSecret')}
        </p>
      </div>

      {createMutation.isError && (
        <Alert>
          {messageForPeople(error) ??
            (error instanceof ApiError && error.status === 400
              ? t(`alertChannels.urlInvalid.${kind}`)
              : t('alertChannels.createFailed'))}
        </Alert>
      )}

      <div className="flex justify-end">
        <button
          type="submit"
          disabled={createMutation.isPending}
          className="rounded-xl bg-[var(--yuzu)] hover:bg-[var(--yuzu-hover)] text-[var(--on-yuzu)] font-semibold px-5 py-2.5 text-sm disabled:opacity-50 cursor-pointer"
        >
          {t('alertChannels.create')}
        </button>
      </div>
    </form>
  );
}

function SigningSecret({ name, secret, onDone }: { name: string; secret: string; onDone: () => void }) {
  const { t } = useTranslation();
  const [copied, setCopied] = useState(false);

  async function copy() {
    try {
      await navigator.clipboard.writeText(secret);
      setCopied(true);
      setTimeout(() => setCopied(false), 2000);
    } catch {
      // Clipboard blocked: the text can still be selected.
    }
  }

  return (
    <section role="status" className="rounded-xl border border-[var(--yuzu)] bg-[var(--surface)] p-5 space-y-3">
      <h2 className="font-semibold text-sm">{t('alertChannels.secret', { name })}</h2>
      <p className="text-sm text-[var(--ink-muted)]">{t('alertChannels.secretHint')}</p>
      <div className="flex items-start gap-2">
        <code className="flex-1 min-w-0 rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] px-3 py-2 font-mono text-xs break-all">
          {secret}
        </code>
        <button type="button" onClick={() => void copy()} aria-label={t('alertChannels.copy')} className={buttonClass}>
          {copied ? <Check className="h-4 w-4" /> : <Copy className="h-4 w-4" />}
        </button>
      </div>
      <div className="flex justify-end">
        <button type="button" onClick={onDone} className={buttonClass}>
          {t('alertChannels.done')}
        </button>
      </div>
    </section>
  );
}

function Alert({ children }: { children: ReactNode }) {
  return (
    <div
      role="alert"
      className="rounded-lg border border-[var(--down)] bg-[var(--down-bg)] text-[var(--down-ink)] px-4 py-3 text-sm"
    >
      {children}
    </div>
  );
}
