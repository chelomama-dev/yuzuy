import { useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { FolderPlus, Mail, Plus, Shield, Trash2, UserPlus } from 'lucide-react';
import { useAuth } from '../../core/auth/AuthContext';
import type { MeResponse, ProjectSummary, TeamRole } from '../../core/api/types';
import { formatLocalDate } from '../../core/formatters';

interface TeamsPageProps {
  me: MeResponse | undefined;
  activeTeamId: string;
  projects: ProjectSummary[];
  onSelectTeam: (teamId: string) => void;
}

export function TeamsPage({ me, activeTeamId, projects, onSelectTeam }: TeamsPageProps) {
  const { apiClient } = useAuth();
  const queryClient = useQueryClient();

  const [newTeamName, setNewTeamName] = useState('');
  const [renameValue, setRenameValue] = useState('');
  const [inviteEmail, setInviteEmail] = useState('');
  const [newProjectName, setNewProjectName] = useState('');
  const [actionError, setActionError] = useState<string | null>(null);

  const activeMembership = me?.teams.find((t) => t.teamId === activeTeamId);
  const isAdmin = activeMembership?.role === 'admin';

  const teamDetailQuery = useQuery({
    queryKey: ['team-detail', activeTeamId],
    queryFn: () => apiClient.getTeamDetail(activeTeamId),
    enabled: Boolean(activeTeamId),
  });

  const invitationsQuery = useQuery({
    queryKey: ['team-invitations', activeTeamId],
    queryFn: () => apiClient.getTeamInvitations(activeTeamId),
    enabled: Boolean(activeTeamId && isAdmin),
  });

  const createTeamMutation = useMutation({
    mutationFn: (name: string) => apiClient.createTeam(name),
    onSuccess: async (created) => {
      setActionError(null);
      setNewTeamName('');
      await queryClient.invalidateQueries({ queryKey: ['me'] });
      onSelectTeam(created.teamId);
    },
    onError: (err) => setActionError(err instanceof Error ? err.message : 'Error al crear equipo.'),
  });

  const renameTeamMutation = useMutation({
    mutationFn: (name: string) => apiClient.renameTeam(activeTeamId, name),
    onSuccess: async () => {
      setActionError(null);
      setRenameValue('');
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['me'] }),
        queryClient.invalidateQueries({ queryKey: ['team-detail', activeTeamId] }),
      ]);
    },
    onError: (err) =>
      setActionError(err instanceof Error ? err.message : 'Error al renombrar equipo.'),
  });

  const roleMutation = useMutation({
    mutationFn: ({ userId, role }: { userId: string; role: TeamRole }) =>
      apiClient.updateMemberRole(activeTeamId, userId, role),
    onSuccess: async () => {
      setActionError(null);
      await queryClient.invalidateQueries({ queryKey: ['team-detail', activeTeamId] });
    },
    onError: (err) =>
      setActionError(err instanceof Error ? err.message : 'Error al cambiar el rol.'),
  });

  const removeMemberMutation = useMutation({
    mutationFn: (userId: string) => apiClient.removeMember(activeTeamId, userId),
    onSuccess: async () => {
      setActionError(null);
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['me'] }),
        queryClient.invalidateQueries({ queryKey: ['team-detail', activeTeamId] }),
      ]);
    },
    onError: (err) =>
      setActionError(err instanceof Error ? err.message : 'Error al eliminar miembro.'),
  });

  const inviteMutation = useMutation({
    mutationFn: (email: string) => apiClient.createTeamInvitation(activeTeamId, email),
    onSuccess: async () => {
      setActionError(null);
      setInviteEmail('');
      await queryClient.invalidateQueries({ queryKey: ['team-invitations', activeTeamId] });
    },
    onError: (err) =>
      setActionError(err instanceof Error ? err.message : 'Error al enviar invitación.'),
  });

  const cancelInviteMutation = useMutation({
    mutationFn: (invitationId: string) =>
      apiClient.deleteTeamInvitation(activeTeamId, invitationId),
    onSuccess: async () => {
      setActionError(null);
      await queryClient.invalidateQueries({ queryKey: ['team-invitations', activeTeamId] });
    },
  });

  const acceptInviteMutation = useMutation({
    mutationFn: (invitationId: string) => apiClient.acceptInvitation(invitationId),
    onSuccess: async (joined) => {
      setActionError(null);
      await queryClient.invalidateQueries({ queryKey: ['me'] });
      onSelectTeam(joined.teamId);
    },
  });

  const declineInviteMutation = useMutation({
    mutationFn: (invitationId: string) => apiClient.declineInvitation(invitationId),
    onSuccess: async () => {
      setActionError(null);
      await queryClient.invalidateQueries({ queryKey: ['me'] });
    },
  });

  const createProjectMutation = useMutation({
    mutationFn: (name: string) => apiClient.createProject(activeTeamId, name),
    onSuccess: async () => {
      setActionError(null);
      setNewProjectName('');
      await queryClient.invalidateQueries({ queryKey: ['projects', activeTeamId] });
    },
    onError: (err) =>
      setActionError(err instanceof Error ? err.message : 'Error al crear proyecto.'),
  });

  const deleteProjectMutation = useMutation({
    mutationFn: (projectId: string) => apiClient.deleteProject(activeTeamId, projectId),
    onSuccess: async () => {
      setActionError(null);
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['projects', activeTeamId] }),
        queryClient.invalidateQueries({ queryKey: ['monitors', activeTeamId] }),
      ]);
    },
  });

  function handleCreateTeam(e: FormEvent) {
    e.preventDefault();
    if (newTeamName.trim()) createTeamMutation.mutate(newTeamName.trim());
  }

  function handleRenameTeam(e: FormEvent) {
    e.preventDefault();
    if (renameValue.trim()) renameTeamMutation.mutate(renameValue.trim());
  }

  function handleInvite(e: FormEvent) {
    e.preventDefault();
    if (inviteEmail.trim()) inviteMutation.mutate(inviteEmail.trim());
  }

  function handleCreateProject(e: FormEvent) {
    e.preventDefault();
    if (newProjectName.trim()) createProjectMutation.mutate(newProjectName.trim());
  }

  const pendingInvitations = me?.invitations ?? [];
  const team = teamDetailQuery.data;

  return (
    <div className="space-y-6">
      <header>
        <p className="text-xs uppercase tracking-wider text-[var(--ink-subtle)]">
          Multi-tenancy y permisos
        </p>
        <h1 className="text-2xl font-bold tracking-tight mt-1">Equipos, Proyectos e Invitaciones</h1>
      </header>

      {actionError && (
        <div
          role="alert"
          className="rounded-lg border border-[var(--down)] bg-[var(--down-bg)] text-[var(--down-ink)] px-4 py-3 text-sm"
        >
          {actionError}
        </div>
      )}

      {pendingInvitations.length > 0 && (
        <section className="rounded-xl border border-[var(--yuzu)] bg-[var(--yuzu-tint)]/30 p-5 space-y-3">
          <h2 className="text-sm font-semibold flex items-center gap-2">
            <Mail className="h-4 w-4 text-[var(--yuzu-ink)]" />
            Invitaciones pendientes para ti ({pendingInvitations.length})
          </h2>
          <ul className="space-y-2">
            {pendingInvitations.map((inv) => (
              <li
                key={inv.invitationId}
                className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 rounded-lg border border-[var(--border)] bg-[var(--surface)] px-4 py-3"
              >
                <div className="text-sm">
                  <strong>{inv.team.name}</strong>{' '}
                  <span className="text-xs text-[var(--ink-muted)]">
                    · invitado por {inv.invitedBy ?? 'Alguien'} · caduca el{' '}
                    {formatLocalDate(inv.expiresAt)}
                  </span>
                </div>
                <div className="flex items-center gap-2">
                  <button
                    type="button"
                    onClick={() => acceptInviteMutation.mutate(inv.invitationId)}
                    className="rounded-lg bg-[var(--yuzu)] hover:bg-[var(--yuzu-hover)] text-[var(--on-yuzu)] font-semibold px-3 py-1.5 text-xs cursor-pointer"
                  >
                    Aceptar
                  </button>
                  <button
                    type="button"
                    onClick={() => declineInviteMutation.mutate(inv.invitationId)}
                    className="rounded-lg border border-[var(--border)] px-3 py-1.5 text-xs text-[var(--ink-muted)] hover:text-[var(--down-ink)] cursor-pointer"
                  >
                    Rechazar
                  </button>
                </div>
              </li>
            ))}
          </ul>
        </section>
      )}

      <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
        <section className="rounded-xl border border-[var(--border)] bg-[var(--surface)] p-5 space-y-4">
          <h2 className="text-sm font-semibold">Crear nuevo equipo</h2>
          <form onSubmit={handleCreateTeam} className="flex gap-2">
            <input
              type="text"
              required
              maxLength={80}
              value={newTeamName}
              onChange={(e) => setNewTeamName(e.target.value)}
              placeholder="Ej. Plataforma Backend"
              aria-label="Nombre del nuevo equipo"
              className="flex-1 rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] px-3 py-2 text-sm text-[var(--ink)] focus:outline-none focus:border-[var(--yuzu)]"
            />
            <button
              type="submit"
              disabled={createTeamMutation.isPending}
              className="inline-flex items-center gap-1.5 rounded-lg bg-[var(--yuzu)] hover:bg-[var(--yuzu-hover)] text-[var(--on-yuzu)] font-semibold px-4 py-2 text-sm cursor-pointer disabled:opacity-50"
            >
              <Plus className="h-4 w-4" />
              Crear equipo
            </button>
          </form>

          {isAdmin && team && (
            <form onSubmit={handleRenameTeam} className="pt-3 border-t border-[var(--border)] space-y-2">
              <span className="text-xs text-[var(--ink-subtle)]">
                Renombrar equipo activo ({team.name})
              </span>
              <div className="flex gap-2">
                <input
                  type="text"
                  maxLength={80}
                  value={renameValue}
                  onChange={(e) => setRenameValue(e.target.value)}
                  placeholder="Nuevo nombre"
                  aria-label="Renombrar equipo"
                  className="flex-1 rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] px-3 py-1.5 text-sm text-[var(--ink)] focus:outline-none focus:border-[var(--yuzu)]"
                />
                <button
                  type="submit"
                  disabled={renameTeamMutation.isPending || !renameValue.trim()}
                  className="rounded-lg border border-[var(--border)] bg-[var(--surface-raised)] hover:border-[var(--yuzu)] px-3 py-1.5 text-xs font-medium cursor-pointer disabled:opacity-50"
                >
                  Renombrar
                </button>
              </div>
            </form>
          )}
        </section>

        {activeTeamId && (
          <section className="rounded-xl border border-[var(--border)] bg-[var(--surface)] p-5 space-y-4">
            <h2 className="text-sm font-semibold flex items-center gap-2">
              <FolderPlus className="h-4 w-4 text-[var(--yuzu-ink)]" />
              Proyectos de {activeMembership?.name ?? 'tu equipo'} ({projects.length})
            </h2>

            <form onSubmit={handleCreateProject} className="flex gap-2">
              <input
                type="text"
                required
                maxLength={80}
                value={newProjectName}
                onChange={(e) => setNewProjectName(e.target.value)}
                placeholder="Ej. Staging"
                aria-label="Nombre del nuevo proyecto"
                className="flex-1 rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] px-3 py-2 text-sm text-[var(--ink)] focus:outline-none focus:border-[var(--yuzu)]"
              />
              <button
                type="submit"
                disabled={createProjectMutation.isPending}
                className="rounded-lg border border-[var(--border)] bg-[var(--surface-raised)] hover:border-[var(--yuzu)] px-3 py-2 text-xs font-medium cursor-pointer disabled:opacity-50"
              >
                Añadir proyecto
              </button>
            </form>

            {projects.length === 0 ? (
              <p className="text-xs text-[var(--ink-muted)]">Sin proyectos todavía.</p>
            ) : (
              <ul className="divide-y divide-[var(--border)] text-sm">
                {projects.map((p) => (
                  <li key={p.projectId} className="py-2 flex items-center justify-between gap-2">
                    <div>
                      <span className="font-medium">{p.name}</span>
                      <span className="text-xs text-[var(--ink-subtle)] ml-2">
                        ({p.monitorCount} monitores)
                      </span>
                    </div>
                    <button
                      type="button"
                      aria-label={`Eliminar proyecto ${p.name}`}
                      onClick={() => deleteProjectMutation.mutate(p.projectId)}
                      className="p-1 text-[var(--ink-muted)] hover:text-[var(--down-ink)] cursor-pointer"
                    >
                      <Trash2 className="h-3.5 w-3.5" />
                    </button>
                  </li>
                ))}
              </ul>
            )}
          </section>
        )}
      </div>

      {activeTeamId && (
        <section className="rounded-xl border border-[var(--border)] bg-[var(--surface)] overflow-hidden">
          <div className="px-5 py-4 border-b border-[var(--border)] flex items-center justify-between">
            <h2 className="font-semibold text-sm flex items-center gap-2">
              <Shield className="h-4 w-4 text-[var(--yuzu-ink)]" />
              Miembros de {team?.name ?? activeMembership?.name ?? 'equipo'} ({team?.members.length ?? 0})
            </h2>
          </div>

          {teamDetailQuery.isLoading ? (
            <div className="p-5 text-sm text-[var(--ink-muted)]">Cargando miembros...</div>
          ) : (
            <div className="overflow-x-auto">
              <table className="w-full text-left text-sm">
                <thead className="border-b border-[var(--border)] text-xs uppercase tracking-wider text-[var(--ink-subtle)]">
                  <tr>
                    <th className="px-5 py-3 font-medium">Miembro</th>
                    <th className="px-5 py-3 font-medium">Email</th>
                    <th className="px-5 py-3 font-medium">Rol</th>
                    <th className="px-5 py-3 font-medium text-right">Acciones</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[var(--border)]">
                  {(team?.members ?? []).map((member) => {
                    const isSelf = member.userId === me?.userId;
                    return (
                      <tr key={member.userId}>
                        <td className="px-5 py-3 font-medium">
                          {member.displayName ?? 'Usuario'} {isSelf && '(tú)'}
                        </td>
                        <td className="px-5 py-3 font-mono text-xs text-[var(--ink-muted)]">
                          {member.email ?? '—'}
                        </td>
                        <td className="px-5 py-3">
                          <span className="text-xs font-mono px-2 py-0.5 rounded bg-[var(--surface-raised)] border border-[var(--border)]">
                            {member.role}
                          </span>
                        </td>
                        <td className="px-5 py-3 text-right space-x-2">
                          {isAdmin && !isSelf && (
                            <button
                              type="button"
                              onClick={() =>
                                roleMutation.mutate({
                                  userId: member.userId,
                                  role: member.role === 'admin' ? 'member' : 'admin',
                                })
                              }
                              className="text-xs text-[var(--ink-muted)] hover:text-[var(--ink)] underline cursor-pointer"
                            >
                              {member.role === 'admin' ? 'Hacer member' : 'Hacer admin'}
                            </button>
                          )}
                          {(isAdmin || isSelf) && (
                            <button
                              type="button"
                              onClick={() => removeMemberMutation.mutate(member.userId)}
                              className="text-xs text-[var(--down-ink)] hover:underline cursor-pointer"
                            >
                              {isSelf ? 'Salir' : 'Expulsar'}
                            </button>
                          )}
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>
          )}
        </section>
      )}

      {isAdmin && (
        <section className="rounded-xl border border-[var(--border)] bg-[var(--surface)] p-5 space-y-4">
          <h2 className="text-sm font-semibold flex items-center gap-2">
            <UserPlus className="h-4 w-4 text-[var(--yuzu-ink)]" />
            Invitar al equipo por email (caduca en 7 días)
          </h2>

          <form onSubmit={handleInvite} className="flex flex-col sm:flex-row gap-2">
            <input
              type="email"
              required
              value={inviteEmail}
              onChange={(e) => setInviteEmail(e.target.value)}
              placeholder="persona@empresa.com"
              aria-label="Email para invitar"
              className="flex-1 rounded-lg bg-[var(--surface-raised)] border border-[var(--border)] px-3 py-2 text-sm text-[var(--ink)] focus:outline-none focus:border-[var(--yuzu)]"
            />
            <button
              type="submit"
              disabled={inviteMutation.isPending}
              className="rounded-lg bg-[var(--yuzu)] hover:bg-[var(--yuzu-hover)] text-[var(--on-yuzu)] font-semibold px-4 py-2 text-sm cursor-pointer disabled:opacity-50"
            >
              Enviar invitación
            </button>
          </form>

          {(invitationsQuery.data ?? []).length > 0 && (
            <ul className="divide-y divide-[var(--border)] text-xs">
              {(invitationsQuery.data ?? []).map((inv) => (
                <li key={inv.invitationId} className="py-2.5 flex items-center justify-between gap-2">
                  <div>
                    <span className="font-mono text-[var(--ink)]">{inv.email}</span>
                    <span className="text-[var(--ink-subtle)] ml-2">
                      · caduca el {formatLocalDate(inv.expiresAt)}
                    </span>
                  </div>
                  <button
                    type="button"
                    onClick={() => cancelInviteMutation.mutate(inv.invitationId)}
                    className="text-[var(--down-ink)] hover:underline cursor-pointer"
                  >
                    Revocar
                  </button>
                </li>
              ))}
            </ul>
          )}
        </section>
      )}
    </div>
  );
}
