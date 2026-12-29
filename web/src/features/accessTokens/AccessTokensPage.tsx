import { useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Check, Copy } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { useAuth } from '../../core/auth/AuthContext';
import { ApiError } from '../../core/api/client';
import type { AccessToken, AccessTokenScope, CreatedAccessToken } from '../../core/api/types';
import { formatLocalDate, formatLocalDateTime } from '../../core/formatters';

/** Up to the API's maximum (CreateAccessTokenHandler.cs). */
const EXPIRY_DAYS = [30, 90, 365];

const inputClass =
  'w-full rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] px-3 py-2 text-sm text-[var(--ink)] focus:outline-none focus:border-[var(--yuzu)]';
const buttonClass =
  'rounded-xl border border-[var(--border)] px-3 py-2 text-sm text-[var(--ink-muted)] hover:text-[var(--ink)] cursor-pointer';

/** The user's own tokens for one team. The CLI's `login` sends people here. */
export function AccessTokensPage({ teamId, teamName }: { teamId: string; teamName: string }) {
  const { t } = useTranslation();
  const { apiClient } = useAuth();
  const queryClient = useQueryClient();

  const [name, setName] = useState('');
  const [scope, setScope] = useState<AccessTokenScope>('read');
  const [expiresInDays, setExpiresInDays] = useState(90);
  const [created, setCreated] = useState<CreatedAccessToken | null>(null);
  const [revoking, setRevoking] = useState<AccessToken | null>(null);

  const tokensQuery = useQuery({
    queryKey: ['access-tokens', teamId],
    queryFn: () => apiClient.getAccessTokens(teamId),
    enabled: Boolean(teamId),
  });

  const createMutation = useMutation({
    mutationFn: () => apiClient.createAccessToken(teamId, { name: name.trim(), scope, expiresInDays }),
    onSuccess: async (token) => {
      setCreated(token);
      setName('');
      await queryClient.invalidateQueries({ queryKey: ['access-tokens', teamId] });
    },
  });

  const revokeMutation = useMutation({
    mutationFn: (tokenId: string) => apiClient.revokeAccessToken(teamId, tokenId),
    onSuccess: async (_result, tokenId) => {
      if (created?.tokenId === tokenId) setCreated(null);
      await queryClient.invalidateQueries({ queryKey: ['access-tokens', teamId] });
    },
    onSettled: () => setRevoking(null),
  });

  function handleSubmit(e: FormEvent) {
    e.preventDefault();
    createMutation.mutate();
  }

  const createError = createMutation.error;
  const tokens = tokensQuery.data ?? [];

  return (
    <div className="max-w-3xl space-y-6">
      <div className="space-y-2">
        <h1 className="text-2xl font-bold tracking-tight">{t('accessTokens.title')}</h1>
        <p className="text-sm text-[var(--ink-muted)]">{t('accessTokens.intro', { team: teamName })}</p>
      </div>

      {created && <NewToken token={created} onDone={() => setCreated(null)} />}

      <form
        onSubmit={handleSubmit}
        className="rounded-xl border border-[var(--border)] bg-[var(--surface)] p-5 space-y-4"
      >
        <h2 className="font-semibold text-sm">{t('accessTokens.new')}</h2>
        <label className="block space-y-1.5">
          <span className="text-xs text-[var(--ink-muted)]">{t('accessTokens.name')}</span>
          <input
            type="text"
            required
            maxLength={80}
            value={name}
            onChange={(e) => setName(e.target.value)}
            placeholder={t('accessTokens.namePlaceholder')}
            className={inputClass}
          />
        </label>
        <div className="grid sm:grid-cols-2 gap-4">
          <label className="block space-y-1.5">
            <span className="text-xs text-[var(--ink-muted)]">{t('accessTokens.scope')}</span>
            <select
              value={scope}
              onChange={(e) => setScope(e.target.value as AccessTokenScope)}
              className={inputClass}
            >
              <option value="read">{t('accessTokens.scopes.read')}</option>
              <option value="write">{t('accessTokens.scopes.write')}</option>
            </select>
          </label>
          <label className="block space-y-1.5">
            <span className="text-xs text-[var(--ink-muted)]">{t('accessTokens.expiry')}</span>
            <select
              value={expiresInDays}
              onChange={(e) => setExpiresInDays(Number(e.target.value))}
              className={inputClass}
            >
              {EXPIRY_DAYS.map((days) => (
                <option key={days} value={days}>
                  {t('accessTokens.days', { count: days })}
                </option>
              ))}
            </select>
          </label>
        </div>
        <p className="text-xs text-[var(--ink-subtle)]">
          {scope === 'read' ? t('accessTokens.readHint') : t('accessTokens.writeHint')}
        </p>

        {createMutation.isError && (
          <Alert>
            {/* 409 (limit) and 429 come with a message for people; validation details are for developers. */}
            {createError instanceof ApiError && (createError.status === 409 || createError.status === 429)
              ? createError.message
              : t('accessTokens.createFailed')}
          </Alert>
        )}

        <div className="flex justify-end">
          <button
            type="submit"
            disabled={createMutation.isPending}
            className="rounded-xl bg-[var(--yuzu)] hover:bg-[var(--yuzu-hover)] text-[var(--on-yuzu)] font-semibold px-5 py-2.5 text-sm disabled:opacity-50 cursor-pointer"
          >
            {t('accessTokens.create')}
          </button>
        </div>
      </form>

      <section className="rounded-xl border border-[var(--border)] bg-[var(--surface)] overflow-hidden">
        <h2 className="font-semibold text-sm px-5 py-4 border-b border-[var(--border)]">
          {t('accessTokens.yours', { count: tokens.length })}
        </h2>
        {revokeMutation.isError && (
          <div className="p-4">
            <Alert>{t('accessTokens.revokeFailed')}</Alert>
          </div>
        )}
        {revoking && (
          <div
            role="alertdialog"
            aria-label={t('accessTokens.revoke', { name: revoking.name })}
            className="m-4 rounded-xl border border-[var(--down)] p-4 flex flex-col sm:flex-row sm:items-center gap-3 justify-between"
          >
            <p className="text-sm">{t('accessTokens.revokeConfirm', { name: revoking.name })}</p>
            <div className="flex gap-2 shrink-0">
              <button type="button" onClick={() => setRevoking(null)} className={buttonClass}>
                {t('common.cancel')}
              </button>
              <button
                type="button"
                disabled={revokeMutation.isPending}
                onClick={() => revokeMutation.mutate(revoking.tokenId)}
                className="rounded-xl bg-[var(--down-bg)] text-[var(--down-ink)] font-semibold px-3 py-2 text-sm cursor-pointer disabled:opacity-50"
              >
                {t('accessTokens.revokeAction')}
              </button>
            </div>
          </div>
        )}
        {tokens.length === 0 ? (
          <p className="p-6 text-sm text-[var(--ink-muted)]">
            {tokensQuery.isError
              ? t('accessTokens.loadFailed')
              : tokensQuery.isSuccess
                ? t('accessTokens.empty')
                : t('accessTokens.loading')}
          </p>
        ) : (
          <ul className="divide-y divide-[var(--border)]">
            {tokens.map((token) => (
              <li key={token.tokenId} className="px-5 py-3 flex items-center justify-between gap-4">
                <div className="min-w-0 space-y-1">
                  <div className="text-sm font-medium break-words">
                    {token.name}{' '}
                    <span className="ml-1 text-xs font-mono px-2 py-0.5 rounded bg-[var(--surface-raised)] border border-[var(--border)]">
                      {t(`accessTokens.scopes.${token.scope}`)}
                    </span>
                  </div>
                  <div className="text-xs text-[var(--ink-muted)]">
                    <Expiry expiresAt={token.expiresAt} />
                    {' · '}
                    {token.lastUsedAt
                      ? t('accessTokens.lastUsed', { date: formatLocalDateTime(token.lastUsedAt) })
                      : t('accessTokens.neverUsed')}
                  </div>
                </div>
                <button
                  type="button"
                  onClick={() => setRevoking(token)}
                  aria-label={t('accessTokens.revoke', { name: token.name })}
                  className="text-xs text-[var(--down-ink)] hover:underline cursor-pointer"
                >
                  {t('accessTokens.revokeAction')}
                </button>
              </li>
            ))}
          </ul>
        )}
      </section>
    </div>
  );
}

function Expiry({ expiresAt }: { expiresAt: string }) {
  const { t } = useTranslation();
  const date = formatLocalDate(expiresAt);
  return new Date(expiresAt) <= new Date() ? (
    <span className="text-[var(--down-ink)]">{t('accessTokens.expired', { date })}</span>
  ) : (
    <span>{t('accessTokens.expires', { date })}</span>
  );
}

function NewToken({ token, onDone }: { token: CreatedAccessToken; onDone: () => void }) {
  const { t } = useTranslation();
  const [copied, setCopied] = useState(false);

  async function copy() {
    try {
      await navigator.clipboard.writeText(token.token);
      setCopied(true);
      setTimeout(() => setCopied(false), 2000);
    } catch {
      // Clipboard blocked: the text can still be selected.
    }
  }

  return (
    <section
      role="status"
      className="rounded-xl border border-[var(--yuzu)] bg-[var(--surface)] p-5 space-y-3"
    >
      <h2 className="font-semibold text-sm">{t('accessTokens.created', { name: token.name })}</h2>
      <p className="text-sm text-[var(--ink-muted)]">{t('accessTokens.createdHint')}</p>
      <div className="flex items-start gap-2">
        <code className="flex-1 min-w-0 rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] px-3 py-2 font-mono text-xs break-all">
          {token.token}
        </code>
        <button type="button" onClick={() => void copy()} aria-label={t('accessTokens.copy')} className={buttonClass}>
          {copied ? <Check className="h-4 w-4" /> : <Copy className="h-4 w-4" />}
        </button>
      </div>
      <div className="flex justify-end">
        <button type="button" onClick={onDone} className={buttonClass}>
          {t('accessTokens.done')}
        </button>
      </div>
    </section>
  );
}

function Alert({ children }: { children: string }) {
  return (
    <div
      role="alert"
      className="rounded-lg border border-[var(--down)] bg-[var(--down-bg)] text-[var(--down-ink)] px-4 py-3 text-sm"
    >
      {children}
    </div>
  );
}
