import { useEffect, useState, type FormEvent } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { BellOff, Mail, Trash2, User } from 'lucide-react';
import { useAuth } from '../../core/auth/AuthContext';
import type { MeResponse } from '../../core/api/types';

interface SettingsPageProps {
  me: MeResponse | undefined;
}

const COMMON_TIMEZONES = [
  'Europe/Madrid',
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

export function SettingsPage({ me }: SettingsPageProps) {
  const { apiClient, signOut } = useAuth();
  const queryClient = useQueryClient();

  const [timeZone, setTimeZone] = useState(me?.timeZone ?? 'Europe/Madrid');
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

  return (
    <div className="max-w-2xl space-y-6">
      <header>
        <p className="text-xs uppercase tracking-wider text-[var(--ink-subtle)]">Cuenta personal</p>
        <h1 className="text-2xl font-bold tracking-tight mt-1">Ajustes</h1>
      </header>

      <section className="rounded-xl border border-[var(--border)] bg-[var(--surface)] p-5 space-y-3">
        <h2 className="text-sm font-semibold flex items-center gap-2">
          <User className="h-4 w-4 text-[var(--yuzu-ink)]" />
          Perfil
        </h2>
        <dl className="grid grid-cols-1 sm:grid-cols-2 gap-3 text-sm">
          <div>
            <dt className="text-xs text-[var(--ink-subtle)]">Nombre</dt>
            <dd className="font-medium mt-0.5">{me?.displayName ?? '—'}</dd>
          </div>
          <div>
            <dt className="text-xs text-[var(--ink-subtle)]">Correo verificado</dt>
            <dd className="font-mono text-xs mt-1 text-[var(--ink-muted)]">{me?.email ?? '—'}</dd>
          </div>
        </dl>
      </section>

      <form
        onSubmit={handleSave}
        className="rounded-xl border border-[var(--border)] bg-[var(--surface)] p-5 space-y-4"
      >
        <h2 className="text-sm font-semibold flex items-center gap-2">
          <BellOff className="h-4 w-4 text-[var(--yuzu-ink)]" />
          Notificaciones
        </h2>

        <label className="block space-y-1.5">
          <span className="text-xs text-[var(--ink-muted)]">Zona horaria (IANA)</span>
          <select
            aria-label="Zona horaria"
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
          <span>Silenciar notificaciones push durante un horario</span>
        </label>

        {quietEnabled && (
          <div className="grid grid-cols-2 gap-4">
            <label className="block space-y-1.5">
              <span className="text-xs text-[var(--ink-muted)]">Inicio</span>
              <input
                type="time"
                required
                value={quietStart}
                onChange={(e) => setQuietStart(e.target.value)}
                className="w-full rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] px-3 py-2 text-sm font-mono text-[var(--ink)]"
              />
            </label>
            <label className="block space-y-1.5">
              <span className="text-xs text-[var(--ink-muted)]">Fin</span>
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
            <span>Recibir alertas por email</span>
          </label>
          <p className="text-xs text-[var(--ink-muted)] pl-6.5">
            Te avisamos en {me?.email ?? 'tu correo'} cuando un monitor cae, se recupera o su
            certificado va a caducar. Las horas silenciosas no se aplican al email.
          </p>
        </div>

        {updateMutation.isError && (
          <div
            role="alert"
            className="rounded-lg border border-[var(--down)] bg-[var(--down-bg)] text-[var(--down-ink)] px-3.5 py-2 text-xs"
          >
            {updateMutation.error instanceof Error
              ? updateMutation.error.message
              : 'Error al guardar preferencias.'}
          </div>
        )}

        <div className="flex items-center justify-between gap-3 pt-1">
          {savedNotice ? (
            <span className="text-xs text-[var(--up-ink)]">Preferencias guardadas.</span>
          ) : (
            <span />
          )}
          <button
            type="submit"
            disabled={updateMutation.isPending}
            className="rounded-xl bg-[var(--yuzu)] hover:bg-[var(--yuzu-hover)] text-[var(--on-yuzu)] font-semibold px-4 py-2 text-sm cursor-pointer disabled:opacity-50"
          >
            {updateMutation.isPending ? 'Guardando...' : 'Guardar preferencias'}
          </button>
        </div>
      </form>

      <section className="rounded-xl border border-[var(--down)] bg-[var(--down-bg)]/40 p-5 space-y-3">
        <h2 className="text-sm font-semibold text-[var(--down-ink)] flex items-center gap-2">
          <Trash2 className="h-4 w-4" />
          Eliminar cuenta permanentemente
        </h2>
        <p className="text-xs text-[var(--ink-muted)] leading-relaxed">
          Esta acción borra tu perfil, dispositivos push, membresías y cualquier equipo del que seas
          el último miembro. Escribe <code className="font-mono text-[var(--ink)]">ELIMINAR</code>{' '}
          para confirmar.
        </p>
        <div className="flex flex-col sm:flex-row gap-2">
          <input
            type="text"
            value={deleteConfirm}
            onChange={(e) => setDeleteConfirm(e.target.value)}
            placeholder="ELIMINAR"
            aria-label="Confirmar eliminación de cuenta"
            className="flex-1 rounded-lg bg-[var(--surface)] border border-[var(--border)] px-3 py-2 text-sm font-mono text-[var(--ink)]"
          />
          <button
            type="button"
            disabled={deleteConfirm !== 'ELIMINAR' || deleteAccountMutation.isPending}
            onClick={() => deleteAccountMutation.mutate()}
            className="rounded-lg bg-[var(--down)] text-white font-semibold px-4 py-2 text-sm cursor-pointer disabled:opacity-40"
          >
            {deleteAccountMutation.isPending ? 'Eliminando...' : 'Eliminar mi cuenta'}
          </button>
        </div>
      </section>
    </div>
  );
}
