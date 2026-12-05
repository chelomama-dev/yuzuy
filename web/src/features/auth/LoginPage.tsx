import { ShieldCheck } from 'lucide-react';
import { useAuth } from '../../core/auth/AuthContext';

export function LoginPage() {
  const { isDemoMode, error, signIn } = useAuth();

  return (
    <div className="min-h-screen flex items-center justify-center bg-[var(--bg)] text-[var(--ink)] p-6">
      <div className="w-full max-w-md rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-8 space-y-6">
        <div className="flex items-center gap-3">
          <div className="h-10 w-10 rounded-xl bg-[var(--yuzu)] text-[var(--on-yuzu)] flex items-center justify-center">
            <ShieldCheck className="h-5 w-5" />
          </div>
          <div>
            <h1 className="text-xl font-bold tracking-tight">Yuzuy Web</h1>
            <p className="text-xs text-[var(--ink-muted)]">
              Monitorización de APIs, latencia real y certificados SSL
            </p>
          </div>
        </div>

        <p className="text-sm text-[var(--ink-muted)] leading-relaxed">
          Accede con tu cuenta de Yuzuy para gestionar monitores, revisar diffs de incidentes y
          consultar métricas de tu equipo desde escritorio.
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
          {isDemoMode ? 'Entrar en modo demo' : 'Iniciar sesión con email'}
        </button>

        {isDemoMode && (
          <p className="text-xs text-center text-[var(--ink-subtle)]">
            Modo demo activo (<code className="font-mono">VITE_DEMO=true</code>): datos locales en
            memoria sin conectar al backend.
          </p>
        )}
      </div>
    </div>
  );
}
