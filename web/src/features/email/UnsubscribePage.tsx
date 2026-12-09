import { useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { unsubscribeEmailAlerts } from '../../core/api/client';

type State = 'idle' | 'sending' | 'done' | 'error';

/**
 * Landing of the "Dejar de recibir alertas por email" link (ADR 0009). Works without signing in, and only
 * unsubscribes after a click: mail scanners open links on their own, so loading the page must change nothing.
 */
export function UnsubscribePage() {
  const [params] = useSearchParams();
  const token = params.get('token') ?? '';
  const [state, setState] = useState<State>(token ? 'idle' : 'error');

  async function confirm() {
    setState('sending');
    try {
      await unsubscribeEmailAlerts(token);
      setState('done');
    } catch {
      setState('error');
    }
  }

  return (
    <div className="min-h-screen flex items-center justify-center bg-[var(--bg)] text-[var(--ink)] p-6">
      <div className="w-full max-w-md rounded-2xl border border-[var(--border)] bg-[var(--surface)] p-8 space-y-5">
        <div className="flex items-center gap-3">
          <img src="/icon-512.png" alt="" width={40} height={40} className="h-10 w-10 rounded-xl" />
          <h1 className="text-xl font-bold tracking-tight">Alertas por email</h1>
        </div>

        {state === 'done' ? (
          <p role="status" className="text-sm leading-relaxed">
            Listo: ya no recibirás alertas por email. Las notificaciones push no cambian, y puedes
            volver a activar los emails cuando quieras en Ajustes.
          </p>
        ) : state === 'error' ? (
          <div
            role="alert"
            className="rounded-lg border border-[var(--down)] bg-[var(--down-bg)] text-[var(--down-ink)] px-3.5 py-2.5 text-sm"
          >
            {token
              ? 'No hemos podido darte de baja. Inténtalo de nuevo o desactiva las alertas en Ajustes.'
              : 'Este enlace no es válido. Puedes desactivar las alertas por email en Ajustes.'}
          </div>
        ) : (
          <>
            <p className="text-sm text-[var(--ink-muted)] leading-relaxed">
              Dejarás de recibir emails cuando un monitor de tus equipos caiga, se recupere o su
              certificado esté a punto de caducar. Las notificaciones push seguirán llegando.
            </p>
            <button
              type="button"
              onClick={() => void confirm()}
              disabled={state === 'sending'}
              className="w-full rounded-xl bg-[var(--yuzu)] hover:bg-[var(--yuzu-hover)] text-[var(--on-yuzu)] font-semibold py-3 px-4 text-sm cursor-pointer disabled:opacity-50"
            >
              {state === 'sending' ? 'Dándote de baja...' : 'Dejar de recibir alertas por email'}
            </button>
          </>
        )}

        <a href="/" className="block text-center text-xs text-[var(--ink-subtle)] hover:text-[var(--ink)]">
          Ir a Yuzuy
        </a>
      </div>
    </div>
  );
}
