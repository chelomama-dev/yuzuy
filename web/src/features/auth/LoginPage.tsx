import { Trans, useTranslation } from 'react-i18next';
import { useAuth } from '../../core/auth/AuthContext';

export function LoginPage() {
  const { t } = useTranslation();
  const { isDemoMode, error, signIn } = useAuth();

  return (
    <div className="min-h-screen flex items-center justify-center bg-[var(--bg)] text-[var(--ink)] p-6">
      <div className="w-full max-w-md rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-8 space-y-6">
        <div className="flex items-center gap-3">
          <img src="/icon-512.png" alt="" width={40} height={40} className="h-10 w-10 rounded-xl" />
          <div>
            <h1 className="text-xl font-bold tracking-tight">Yuzuy Web</h1>
            <p className="text-xs text-[var(--ink-muted)]">
              {t('login.tagline')}
            </p>
          </div>
        </div>

        <p className="text-sm text-[var(--ink-muted)] leading-relaxed">
          {t('login.intro')}
        </p>

        {error && (
          <div
            role="alert"
            className="rounded-lg border border-[var(--down)] bg-[var(--down-bg)] text-[var(--down-ink)] px-3.5 py-2.5 text-sm"
          >
            {error}
          </div>
        )}

        <button
          type="button"
          onClick={() => void signIn()}
          className="w-full rounded-xl bg-[var(--yuzu)] hover:bg-[var(--yuzu-hover)] text-[var(--on-yuzu)] font-semibold py-3 px-4 text-sm transition-colors cursor-pointer"
        >
          {isDemoMode ? t('login.enterDemo') : t('login.signIn')}
        </button>

        {isDemoMode && (
          <p className="text-xs text-center text-[var(--ink-subtle)]">
            <Trans i18nKey="login.demoNotice" components={{ code: <code className="font-mono" /> }} />
          </p>
        )}
      </div>
    </div>
  );
}
