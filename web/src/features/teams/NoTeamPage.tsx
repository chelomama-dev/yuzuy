import { useState, type FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { ChevronRight, Mail, Plus, UsersRound } from 'lucide-react';
import { useAuth } from '../../core/auth/AuthContext';
import type { PendingInvitation } from '../../core/api/types';

interface NoTeamPageProps {
  invitations: PendingInvitation[];
  onTeamCreated: (teamId: string) => void;
}

/** Shown instead of team-scoped pages until the user creates or joins a team. */
export function NoTeamPage({ invitations, onTeamCreated }: NoTeamPageProps) {
  const { apiClient } = useAuth();
  const queryClient = useQueryClient();
  const [name, setName] = useState('');

  const createTeamMutation = useMutation({
    mutationFn: (teamName: string) => apiClient.createTeam(teamName),
    onSuccess: async (created) => {
      await queryClient.invalidateQueries({ queryKey: ['me'] });
      onTeamCreated(created.teamId);
    },
  });

  function handleSubmit(e: FormEvent) {
    e.preventDefault();
    const trimmed = name.trim();
    if (trimmed) createTeamMutation.mutate(trimmed);
  }

  return (
    <div className="space-y-6">
      {invitations.length > 0 && (
        <Link
          to="/teams"
          className="flex items-center justify-between gap-3 rounded-xl border border-[var(--yuzu)] bg-[var(--yuzu-tint)]/30 px-5 py-4 text-sm font-medium hover:bg-[var(--yuzu-tint)]/50 transition-colors"
        >
          <span className="flex items-center gap-2">
            <Mail className="h-4 w-4 text-[var(--yuzu-ink)]" />
            {invitations.length === 1
              ? 'Tienes 1 invitación pendiente'
              : `Tienes ${invitations.length} invitaciones pendientes`}
          </span>
          <ChevronRight className="h-4 w-4 text-[var(--ink-muted)]" />
        </Link>
      )}

      <section className="mx-auto max-w-md rounded-xl border border-[var(--border)] bg-[var(--surface)] p-6 sm:p-8 mt-8 text-center space-y-5">
        <UsersRound className="h-10 w-10 mx-auto text-[var(--yuzu-ink)]" aria-hidden="true" />
        <div className="space-y-2">
          <h1 className="text-2xl font-bold tracking-tight">Crea tu primer equipo</h1>
          <p className="text-sm text-[var(--ink-muted)]">
            Los monitores pertenecen a un equipo. Créalo para empezar o acepta una invitación.
          </p>
        </div>

        {createTeamMutation.isError && (
          <div
            role="alert"
            className="rounded-lg border border-[var(--down)] bg-[var(--down-bg)] text-[var(--down-ink)] px-4 py-3 text-sm text-left"
          >
            {createTeamMutation.error instanceof Error
              ? createTeamMutation.error.message
              : 'Error al crear equipo.'}
          </div>
        )}

        <form onSubmit={handleSubmit} className="flex flex-col sm:flex-row gap-2 text-left">
          <input
            type="text"
            required
            maxLength={80}
            value={name}
            onChange={(e) => setName(e.target.value)}
            placeholder="Ej. Plataforma Backend"
            aria-label="Nombre del equipo"
            className="flex-1 rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] px-3 py-2 text-sm text-[var(--ink)] focus:outline-none focus:border-[var(--yuzu)]"
          />
          <button
            type="submit"
            disabled={createTeamMutation.isPending || !name.trim()}
            className="inline-flex items-center justify-center gap-1.5 rounded-lg bg-[var(--yuzu)] hover:bg-[var(--yuzu-hover)] text-[var(--on-yuzu)] font-semibold px-4 py-2 text-sm cursor-pointer disabled:opacity-50"
          >
            <Plus className="h-4 w-4" />
            Crear equipo
          </button>
        </form>
      </section>
    </div>
  );
}
