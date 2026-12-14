import { useEffect, useState, type FormEvent } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { BellOff, Languages, Mail, Monitor, Moon, Sun, Trash2, User } from 'lucide-react';
import { Trans, useTranslation } from 'react-i18next';
import { useAuth } from '../../core/auth/AuthContext';
import type { MeResponse } from '../../core/api/types';
import { setThemePreference, useThemePreference, type ThemePreference } from '../../core/theme';
import { currentLanguage, LANGUAGES, setLanguage, type Language } from '../../i18n';

interface SettingsPageProps {
  me: MeResponse | undefined;
}

const COMMON_TIMEZONES = [
  'Europe/Madrid',
  'Europe/Lisbon',
  'Europe/London',
  'Europe/Paris',
  'UTC',
  'America/New_York',
  'America/Chicago',
  'America/Los_Angeles',
  'America/Mexico_City',
  'America/Bogota',
  'America/Argentina/Buenos_Aires',
];

const THEME_OPTIONS: { value: ThemePreference; icon: typeof Sun }[] = [
  { value: 'system', icon: Monitor },
  { value: 'light', icon: Sun },
  { value: 'dark', icon: Moon },
];

export function SettingsPage({ me }: SettingsPageProps) {
  const { t } = useTranslation();
  const { apiClient, signOut } = useAuth();
  const queryClient = useQueryClient();
  const themePreference = useThemePreference();
  const language = currentLanguage();

  const [timeZone, setTimeZone] = useState(me?.timeZone ?? 'UTC');
  const [quietEnabled, setQuietEnabled] = useState(
    Boolean(me?.quietHoursStart && me?.quietHoursEnd),
  );
  const [quietStart, setQuietStart] = useState(me?.quietHoursStart ?? '23:00');
  const [quietEnd, setQuietEnd] = useState(me?.quietHoursEnd ?? '07:30');
  const [emailAlerts, setEmailAlerts] = useState(me?.emailAlertsEnabled ?? true);
  const [savedNotice, setSavedNotice] = useState(false);

  const [deleteConfirm, setDeleteConfirm] = useState('');

  useEffect(() => {
    if (!me) return;
    setTimeZone(me.timeZone);
    setQuietEnabled(Boolean(me.quietHoursStart && me.quietHoursEnd));
    if (me.quietHoursStart) setQuietStart(me.quietHoursStart);
    if (me.quietHoursEnd) setQuietEnd(me.quietHoursEnd);
    setEmailAlerts(me.emailAlertsEnabled);
  }, [me]);

  const updateMutation = useMutation({
    mutationFn: () =>
      apiClient.updateMe({
        timeZone,
        quietHoursStart: quietEnabled ? quietStart : null,
        quietHoursEnd: quietEnabled ? quietEnd : null,
        emailAlertsEnabled: emailAlerts,
      }),
    onSuccess: async () => {
      setSavedNotice(true);
      await queryClient.invalidateQueries({ queryKey: ['me'] });
    },
  });

  // Applied at once on this device, then saved to the profile so push and email follow it (ADR 0010).
  const languageMutation = useMutation({
    mutationFn: async (next: Language) => {
      await setLanguage(next);
      return apiClient.updateMe({ language: next });
    },
    onSuccess: (updated) => {
      queryClient.setQueryData(['me'], updated);
    },
  });

  const deleteAccountMutation = useMutation({
    mutationFn: () => apiClient.deleteMe(),
    onSuccess: async () => {
      queryClient.clear();
      await signOut();
    },
  });

  function handleSave(e: FormEvent) {
    e.preventDefault();
    setSavedNotice(false);
    updateMutation.mutate();
  }

  const timeZones = COMMON_TIMEZONES.includes(timeZone)
    ? COMMON_TIMEZONES
    : [timeZone, ...COMMON_TIMEZONES];

  const deleteWord = t('settings.delete.word');

  return (
    <div className="max-w-2xl space-y-6">
      <header>
        <p className="text-xs uppercase tracking-wider text-[var(--ink-subtle)]">{t('settings.eyebrow')}</p>
        <h1 className="text-2xl font-bold tracking-tight mt-1">{t('nav.settings')}</h1>
      </header>

      <section className="rounded-xl border border-[var(--border)] bg-[var(--surface)] p-5 space-y-3">
        <h2 className="text-sm font-semibold flex items-center gap-2">
          <User className="h-4 w-4 text-[var(--yuzu-ink)]" />
          {t('settings.profile')}
        </h2>
        <dl className="grid grid-cols-1 sm:grid-cols-2 gap-3 text-sm">
          <div>
            <dt className="text-xs text-[var(--ink-subtle)]">{t('settings.name')}</dt>
            <dd className="font-medium mt-0.5">{me?.displayName ?? '—'}</dd>
          </div>
          <div>
            <dt className="text-xs text-[var(--ink-subtle)]">{t('settings.verifiedEmail')}</dt>
            <dd className="font-mono text-xs mt-1 text-[var(--ink-muted)]">{me?.email ?? '—'}</dd>
          </div>
        </dl>
      </section>

      <section className="rounded-xl border border-[var(--border)] bg-[var(--surface)] p-5 space-y-4">
        <h2 className="text-sm font-semibold flex items-center gap-2">
          <Languages className="h-4 w-4 text-[var(--yuzu-ink)]" />
          {t('settings.appearance')}
        </h2>

        <div className="space-y-1.5">
          <span id="theme-label" className="text-xs text-[var(--ink-muted)]">
            {t('settings.theme')}
          </span>
          <div
            role="radiogroup"
            aria-labelledby="theme-label"
            className="grid grid-cols-3 gap-1 rounded-lg border border-[var(--border)] bg-[var(--surface-raised)] p-1"
          >
            {THEME_OPTIONS.map(({ value, icon: Icon }) => (
              <button
                key={value}
                type="button"
                role="radio"
                aria-checked={themePreference === value}
                onClick={() => setThemePreference(value)}
                className={`inline-flex items-center justify-center gap-1.5 rounded-md px-3 py-1.5 text-xs font-medium cursor-pointer ${
                  themePreference === value
                    ? 'bg-[var(--yuzu-tint)] text-[var(--yuzu-ink)]'
                    : 'text-[var(--ink-muted)] hover:text-[var(--ink)]'
                }`}
              >
                <Icon className="h-3.5 w-3.5" aria-hidden="true" />
                {t(`theme.${value}`)}
              </button>
            ))}
          </div>
        </div>

        <div className="space-y-1.5">
          <label htmlFor="settings-language" className="block text-xs text-[var(--ink-muted)]">
            {t('settings.language')}
          </label>
          <select
            id="settings-language"
            aria-describedby="settings-language-hint"
            value={language}
            onChange={(e) => languageMutation.mutate(e.target.value as Language)}
            disabled={languageMutation.isPending}
            className="w-full rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] px-3 py-2 text-sm text-[var(--ink)] focus:outline-none focus:border-[var(--yuzu)]"
          >
            {LANGUAGES.map((lang) => (
              <option key={lang} value={lang}>
                {t(`languages.${lang}`)}
              </option>
            ))}
          </select>
          <p id="settings-language-hint" className="text-xs text-[var(--ink-subtle)]">
            {t('settings.languageHint')}
          </p>
        </div>

        {languageMutation.isError && (
          <div
            role="alert"
            className="rounded-lg border border-[var(--down)] bg-[var(--down-bg)] text-[var(--down-ink)] px-3.5 py-2 text-xs"
          >
            {t('settings.languageSaveFailed')}
          </div>
        )}
      </section>

      <form
        onSubmit={handleSave}
        className="rounded-xl border border-[var(--border)] bg-[var(--surface)] p-5 space-y-4"
      >
        <h2 className="text-sm font-semibold flex items-center gap-2">
          <BellOff className="h-4 w-4 text-[var(--yuzu-ink)]" />
          {t('settings.notifications')}
        </h2>

        <label className="block space-y-1.5">
          <span className="text-xs text-[var(--ink-muted)]">{t('settings.timeZoneIana')}</span>
          <select
            aria-label={t('settings.timeZone')}
            value={timeZone}
            onChange={(e) => setTimeZone(e.target.value)}
            className="w-full rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] px-3 py-2 text-sm text-[var(--ink)] focus:outline-none focus:border-[var(--yuzu)]"
          >
            {timeZones.map((tz) => (
              <option key={tz} value={tz}>
                {tz}
              </option>
            ))}
          </select>
        </label>

        <label className="flex items-center gap-2.5 text-sm cursor-pointer">
          <input
            type="checkbox"
            checked={quietEnabled}
            onChange={(e) => setQuietEnabled(e.target.checked)}
            className="h-4 w-4 accent-[var(--yuzu)]"
          />
          <span>{t('settings.quietHours')}</span>
        </label>

        {quietEnabled && (
          <div className="grid grid-cols-2 gap-4">
            <label className="block space-y-1.5">
              <span className="text-xs text-[var(--ink-muted)]">{t('settings.quietStart')}</span>
              <input
                type="time"
                required
                value={quietStart}
                onChange={(e) => setQuietStart(e.target.value)}
                className="w-full rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] px-3 py-2 text-sm font-mono text-[var(--ink)]"
              />
            </label>
            <label className="block space-y-1.5">
              <span className="text-xs text-[var(--ink-muted)]">{t('settings.quietEnd')}</span>
              <input
                type="time"
                required
                value={quietEnd}
                onChange={(e) => setQuietEnd(e.target.value)}
                className="w-full rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] px-3 py-2 text-sm font-mono text-[var(--ink)]"
              />
            </label>
          </div>
        )}

        <div className="pt-3 border-t border-[var(--border)] space-y-1.5">
          <label className="flex items-center gap-2.5 text-sm cursor-pointer">
            <input
              type="checkbox"
              checked={emailAlerts}
              onChange={(e) => setEmailAlerts(e.target.checked)}
              className="h-4 w-4 accent-[var(--yuzu)]"
            />
            <Mail className="h-4 w-4 text-[var(--yuzu-ink)]" aria-hidden="true" />
            <span>{t('settings.emailAlerts')}</span>
          </label>
          <p className="text-xs text-[var(--ink-muted)] pl-6.5">
            {t('settings.emailAlertsHint', { email: me?.email ?? t('settings.yourEmail') })}
          </p>
        </div>

        {updateMutation.isError && (
          <div
            role="alert"
            className="rounded-lg border border-[var(--down)] bg-[var(--down-bg)] text-[var(--down-ink)] px-3.5 py-2 text-xs"
          >
            {updateMutation.error instanceof Error
              ? updateMutation.error.message
              : t('settings.saveFailed')}
          </div>
        )}

        <div className="flex items-center justify-between gap-3 pt-1">
          {savedNotice ? (
            <span className="text-xs text-[var(--up-ink)]">{t('settings.saved')}</span>
          ) : (
            <span />
          )}
          <button
            type="submit"
            disabled={updateMutation.isPending}
            className="rounded-xl bg-[var(--yuzu)] hover:bg-[var(--yuzu-hover)] text-[var(--on-yuzu)] font-semibold px-4 py-2 text-sm cursor-pointer disabled:opacity-50"
          >
            {updateMutation.isPending ? t('common.saving') : t('settings.save')}
          </button>
        </div>
      </form>

      <section className="rounded-xl border border-[var(--down)] bg-[var(--down-bg)]/40 p-5 space-y-3">
        <h2 className="text-sm font-semibold text-[var(--down-ink)] flex items-center gap-2">
          <Trash2 className="h-4 w-4" />
          {t('settings.delete.title')}
        </h2>
        <p className="text-xs text-[var(--ink-muted)] leading-relaxed">
          <Trans
            i18nKey="settings.delete.body"
            values={{ word: deleteWord }}
            components={{ code: <code className="font-mono text-[var(--ink)]" /> }}
          />
        </p>
        <div className="flex flex-col sm:flex-row gap-2">
          <input
            type="text"
            value={deleteConfirm}
            onChange={(e) => setDeleteConfirm(e.target.value)}
            placeholder={deleteWord}
            aria-label={t('settings.delete.confirmLabel')}
            className="flex-1 rounded-lg bg-[var(--surface)] border border-[var(--border)] px-3 py-2 text-sm font-mono text-[var(--ink)]"
          />
          <button
            type="button"
            disabled={deleteConfirm !== deleteWord || deleteAccountMutation.isPending}
            onClick={() => deleteAccountMutation.mutate()}
            className="rounded-lg bg-[var(--down)] text-white font-semibold px-4 py-2 text-sm cursor-pointer disabled:opacity-40"
          >
            {deleteAccountMutation.isPending ? t('settings.delete.deleting') : t('settings.delete.button')}
          </button>
        </div>
      </section>
    </div>
  );
}
