import { useEffect, useState } from 'react';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { QueryClient, QueryClientProvider, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AuthProvider, useAuth } from './core/auth/AuthContext';
import { AppLayout } from './app/AppLayout';
import { LoginPage } from './features/auth/LoginPage';
import { DashboardPage } from './features/dashboard/DashboardPage';
import { MonitorsPage } from './features/monitors/MonitorsPage';
import { MonitorDetailPage } from './features/monitors/MonitorDetailPage';
import { MonitorFormPage } from './features/monitors/MonitorFormPage';
import { IncidentsPage } from './features/incidents/IncidentsPage';
import { IncidentDetailPage } from './features/incidents/IncidentDetailPage';
import { SectionPlaceholder } from './features/placeholders/SectionPlaceholder';

const queryClient = new QueryClient();

function AuthenticatedApp() {
  const { isAuthenticated, isLoading, apiClient } = useAuth();
  const qc = useQueryClient();
  const [selectedTeamId, setSelectedTeamId] = useState<string>('');
  const [checkingMonitorId, setCheckingMonitorId] = useState<string | null>(null);
  const [checkError, setCheckError] = useState<string | null>(null);

  const meQuery = useQuery({
    queryKey: ['me'],
    queryFn: () => apiClient.getMe(),
    enabled: isAuthenticated,
  });

  const teams = meQuery.data?.teams ?? [];

  useEffect(() => {
    if (!selectedTeamId && teams.length > 0) {
      setSelectedTeamId(teams[0].teamId);
    }
  }, [selectedTeamId, teams]);

  const activeTeamId = selectedTeamId || teams[0]?.teamId || '';
  const activeTeam = teams.find((t) => t.teamId === activeTeamId);

  const projectsQuery = useQuery({
    queryKey: ['projects', activeTeamId],
    queryFn: () => apiClient.getProjects(activeTeamId),
    enabled: isAuthenticated && Boolean(activeTeamId),
  });

  const monitorsQuery = useQuery({
    queryKey: ['monitors', activeTeamId],
    queryFn: () => apiClient.getMonitors(activeTeamId),
    enabled: isAuthenticated && Boolean(activeTeamId),
  });

  const incidentsQuery = useQuery({
    queryKey: ['incidents', activeTeamId],
    queryFn: () => apiClient.getIncidents(activeTeamId),
    enabled: isAuthenticated && Boolean(activeTeamId),
  });

  const checkNowMutation = useMutation({
    mutationFn: (monitorId: string) => apiClient.runCheckNow(activeTeamId, monitorId),
    onMutate: (monitorId) => {
      setCheckError(null);
      setCheckingMonitorId(monitorId);
    },
    onSuccess: async (_result, monitorId) => {
      await Promise.all([
        qc.invalidateQueries({ queryKey: ['monitors', activeTeamId] }),
        qc.invalidateQueries({ queryKey: ['monitor', activeTeamId, monitorId] }),
        qc.invalidateQueries({ queryKey: ['monitor-checks', activeTeamId, monitorId] }),
      ]);
    },
    onError: (err) => {
      setCheckError(
        err instanceof Error ? err.message : 'Error al ejecutar la comprobación manual.',
      );
    },
    onSettled: () => {
      setCheckingMonitorId(null);
    },
  });

  if (isLoading) {
    return (
      <div className="min-h-screen flex items-center justify-center bg-[var(--bg)] text-[var(--ink-muted)] text-sm">
        Comprobando sesión...
      </div>
    );
  }

  if (!isAuthenticated) {
    return <LoginPage />;
  }

  const openIncidentsCount = (incidentsQuery.data ?? []).filter(
    (i) => i.status === 'open',
  ).length;

  return (
    <Routes>
      <Route
        element={
          <AppLayout
            teams={teams}
            selectedTeamId={activeTeamId}
            onSelectTeam={(teamId) => {
              setSelectedTeamId(teamId);
              setCheckError(null);
            }}
            openIncidentsCount={openIncidentsCount}
          />
        }
      >
        <Route
          index
          element={
            <DashboardPage
              teamName={activeTeam?.name ?? 'Tu equipo'}
              monitors={monitorsQuery.data ?? []}
              projects={projectsQuery.data ?? []}
              incidents={incidentsQuery.data ?? []}
              isLoading={meQuery.isLoading || monitorsQuery.isLoading}
              checkingMonitorId={checkingMonitorId}
              checkError={checkError}
              onCheckNow={(id) => checkNowMutation.mutate(id)}
            />
          }
        />
        <Route
          path="monitors"
          element={
            <MonitorsPage
              teamName={activeTeam?.name ?? 'Tu equipo'}
              monitors={monitorsQuery.data ?? []}
              projects={projectsQuery.data ?? []}
              isLoading={meQuery.isLoading || monitorsQuery.isLoading}
              checkingMonitorId={checkingMonitorId}
              checkError={checkError}
              onCheckNow={(id) => checkNowMutation.mutate(id)}
            />
          }
        />
        <Route
          path="monitors/new"
          element={
            <MonitorFormPage teamId={activeTeamId} projects={projectsQuery.data ?? []} />
          }
        />
        <Route
          path="monitors/:monitorId"
          element={<MonitorDetailPage teamId={activeTeamId} />}
        />
        <Route
          path="monitors/:monitorId/edit"
          element={
            <MonitorFormPage teamId={activeTeamId} projects={projectsQuery.data ?? []} />
          }
        />
        <Route
          path="incidents"
          element={
            <IncidentsPage
              teamName={activeTeam?.name ?? 'Tu equipo'}
              incidents={incidentsQuery.data ?? []}
              isLoading={meQuery.isLoading || incidentsQuery.isLoading}
            />
          }
        />
        <Route
          path="incidents/:incidentId"
          element={<IncidentDetailPage teamId={activeTeamId} />}
        />
        <Route
          path="teams"
          element={
            <SectionPlaceholder
              title="Equipos e invitaciones"
              description="Gestión de equipos, roles Admin/Member e invitaciones verificadas por correo electrónico."
              phase="Fase 4"
            />
          }
        />
        <Route
          path="settings"
          element={
            <SectionPlaceholder
              title="Ajustes"
              description="Preferencias de cuenta, zona horaria, horas silenciosas y borrado de cuenta."
              phase="Fase 4"
            />
          }
        />
      </Route>
      <Route path="/auth/callback" element={<Navigate to="/" replace />} />
      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  );
}

export function App() {
  return (
    <QueryClientProvider client={queryClient}>
      <AuthProvider>
        <BrowserRouter>
          <AuthenticatedApp />
        </BrowserRouter>
      </AuthProvider>
    </QueryClientProvider>
  );
}
