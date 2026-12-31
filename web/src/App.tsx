import { useEffect, useState, type ReactElement } from 'react';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { QueryClient, QueryClientProvider, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { AuthProvider, useAuth } from './core/auth/AuthContext';
import { useProfileSync } from './core/profileSync';
import { AppLayout } from './app/AppLayout';
import { LoginPage } from './features/auth/LoginPage';
import { AccessTokensPage } from './features/accessTokens/AccessTokensPage';
import { AlertChannelsPage } from './features/alertChannels/AlertChannelsPage';
import { DashboardPage } from './features/dashboard/DashboardPage';
import { MonitorsPage } from './features/monitors/MonitorsPage';
import { MonitorDetailPage } from './features/monitors/MonitorDetailPage';
import { MonitorFormPage } from './features/monitors/MonitorFormPage';
import { HeartbeatsPage } from './features/heartbeats/HeartbeatsPage';
import { HeartbeatDetailPage } from './features/heartbeats/HeartbeatDetailPage';
import { HeartbeatFormPage } from './features/heartbeats/HeartbeatFormPage';
import { IncidentsPage } from './features/incidents/IncidentsPage';
import { IncidentDetailPage } from './features/incidents/IncidentDetailPage';
import { TeamsPage } from './features/teams/TeamsPage';
import { NoTeamPage } from './features/teams/NoTeamPage';
import { SettingsPage } from './features/settings/SettingsPage';
import { UnsubscribePage } from './features/email/UnsubscribePage';

const queryClient = new QueryClient();

function AuthenticatedApp() {
  const { t } = useTranslation();
  const { isAuthenticated, isLoading, apiClient } = useAuth();
  const qc = useQueryClient();
  // Alert emails link here with ?teamId=, so the incident opens in the right team.
  const [selectedTeamId, setSelectedTeamId] = useState<string>(
    () => new URLSearchParams(window.location.search).get('teamId') ?? '',
  );
  const [checkingMonitorId, setCheckingMonitorId] = useState<string | null>(null);
  const [checkError, setCheckError] = useState<string | null>(null);

  const meQuery = useQuery({
    queryKey: ['me'],
    queryFn: () => apiClient.getMe(),
    enabled: isAuthenticated,
  });

  useProfileSync(meQuery.data, apiClient);

  const teams = meQuery.data?.teams ?? [];

  useEffect(() => {
    if ((!selectedTeamId || !teams.some((t) => t.teamId === selectedTeamId)) && teams.length > 0) {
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

  const heartbeatsQuery = useQuery({
    queryKey: ['heartbeats', activeTeamId],
    queryFn: () => apiClient.getHeartbeats(activeTeamId),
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
        err instanceof Error ? err.message : t('monitors.checkNowFailed'),
      );
    },
    onSettled: () => {
      setCheckingMonitorId(null);
    },
  });

  if (isLoading) {
    return (
      <div className="min-h-screen flex items-center justify-center bg-[var(--bg)] text-[var(--ink-muted)] text-sm">
        {t('auth.checkingSession')}
      </div>
    );
  }

  if (!isAuthenticated) {
    return <LoginPage />;
  }

  // Like the mobile app: everything team-scoped waits until the user creates or joins a team.
  const hasNoTeam = meQuery.isSuccess && teams.length === 0;
  const teamScoped = (element: ReactElement) =>
    hasNoTeam ? (
      <NoTeamPage invitations={meQuery.data.invitations} onTeamCreated={setSelectedTeamId} />
    ) : (
      element
    );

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
          element={teamScoped(
            <DashboardPage
              teamName={activeTeam?.name ?? t('teams.yourTeam')}
              monitors={monitorsQuery.data ?? []}
              heartbeats={heartbeatsQuery.data ?? []}
              projects={projectsQuery.data ?? []}
              incidents={incidentsQuery.data ?? []}
              isLoading={meQuery.isLoading || monitorsQuery.isLoading}
              checkingMonitorId={checkingMonitorId}
              checkError={checkError}
              onCheckNow={(id) => checkNowMutation.mutate(id)}
            />,
          )}
        />
        <Route
          path="monitors"
          element={teamScoped(
            <MonitorsPage
              teamName={activeTeam?.name ?? t('teams.yourTeam')}
              monitors={monitorsQuery.data ?? []}
              projects={projectsQuery.data ?? []}
              isLoading={meQuery.isLoading || monitorsQuery.isLoading}
              checkingMonitorId={checkingMonitorId}
              checkError={checkError}
              onCheckNow={(id) => checkNowMutation.mutate(id)}
            />,
          )}
        />
        <Route
          path="monitors/new"
          element={teamScoped(
            <MonitorFormPage teamId={activeTeamId} projects={projectsQuery.data ?? []} />,
          )}
        />
        <Route
          path="monitors/:monitorId"
          element={teamScoped(<MonitorDetailPage teamId={activeTeamId} />)}
        />
        <Route
          path="monitors/:monitorId/edit"
          element={teamScoped(
            <MonitorFormPage teamId={activeTeamId} projects={projectsQuery.data ?? []} />,
          )}
        />
        <Route
          path="heartbeats"
          element={teamScoped(
            <HeartbeatsPage
              teamName={activeTeam?.name ?? t('teams.yourTeam')}
              heartbeats={heartbeatsQuery.data ?? []}
              projects={projectsQuery.data ?? []}
              isLoading={meQuery.isLoading || heartbeatsQuery.isLoading}
              isError={heartbeatsQuery.isError}
            />,
          )}
        />
        {['heartbeats/new', 'heartbeats/:monitorId/edit'].map((path) => (
          <Route
            key={path}
            path={path}
            element={teamScoped(
              <HeartbeatFormPage teamId={activeTeamId} projects={projectsQuery.data ?? []} />,
            )}
          />
        ))}
        <Route
          path="heartbeats/:monitorId"
          element={teamScoped(<HeartbeatDetailPage teamId={activeTeamId} />)}
        />
        <Route
          path="incidents"
          element={teamScoped(
            <IncidentsPage
              teamName={activeTeam?.name ?? t('teams.yourTeam')}
              incidents={incidentsQuery.data ?? []}
              isLoading={meQuery.isLoading || incidentsQuery.isLoading}
            />,
          )}
        />
        <Route
          path="incidents/:incidentId"
          element={teamScoped(<IncidentDetailPage teamId={activeTeamId} />)}
        />
        <Route
          path="teams"
          element={
            <TeamsPage
              me={meQuery.data}
              activeTeamId={activeTeamId}
              projects={projectsQuery.data ?? []}
              onSelectTeam={setSelectedTeamId}
            />
          }
        />
        <Route
          path="alert-channels"
          element={teamScoped(
            // Keyed, like the tokens: it can be showing a signing secret.
            <AlertChannelsPage
              key={activeTeamId}
              teamId={activeTeamId}
              teamName={activeTeam?.name ?? t('teams.yourTeam')}
              isAdmin={activeTeam?.role === 'admin'}
            />,
          )}
        />
        <Route
          path="access-tokens"
          element={teamScoped(
            // Keyed: a token shown for one team must not stay on screen after switching to another.
            <AccessTokensPage
              key={activeTeamId}
              teamId={activeTeamId}
              teamName={activeTeam?.name ?? t('teams.yourTeam')}
            />,
          )}
        />
        <Route path="settings" element={<SettingsPage me={meQuery.data} />} />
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
          <Routes>
            {/* Public: reached from alert emails without signing in. */}
            <Route path="/baja" element={<UnsubscribePage />} />
            <Route path="*" element={<AuthenticatedApp />} />
          </Routes>
        </BrowserRouter>
      </AuthProvider>
    </QueryClientProvider>
  );
}
