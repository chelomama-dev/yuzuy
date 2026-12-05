import { useEffect, useState } from 'react';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { QueryClient, QueryClientProvider, useQuery } from '@tanstack/react-query';
import { AuthProvider, useAuth } from './core/auth/AuthContext';
import { AppLayout } from './app/AppLayout';
import { LoginPage } from './features/auth/LoginPage';
import { DashboardPage } from './features/dashboard/DashboardPage';
import { SectionPlaceholder } from './features/placeholders/SectionPlaceholder';

const queryClient = new QueryClient();

function AuthenticatedApp() {
  const { isAuthenticated, isLoading, apiClient } = useAuth();
  const [selectedTeamId, setSelectedTeamId] = useState<string>('');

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
    (i) => i.status !== 'Resolved',
  ).length;

  return (
    <Routes>
      <Route
        element={
          <AppLayout
            teams={teams}
            selectedTeamId={activeTeamId}
            onSelectTeam={setSelectedTeamId}
            openIncidentsCount={openIncidentsCount}
          />
        }
      >
        <Route
          index
          element={
            <DashboardPage
              teamName={activeTeam?.teamName ?? 'Tu equipo'}
              monitors={monitorsQuery.data ?? []}
              incidents={incidentsQuery.data ?? []}
              isLoading={meQuery.isLoading || monitorsQuery.isLoading}
            />
          }
        />
        <Route
          path="monitors"
          element={
            <SectionPlaceholder
              title="Monitores"
              description="Listado avanzado, detalle con desglose DNS/TCP/TLS/TTFB, creación/edición y parser de cURL."
              phase="Fase 2–3"
            />
          }
        />
        <Route
          path="incidents"
          element={
            <SectionPlaceholder
              title="Incidentes"
              description="Historial de incidentes con diff lado a lado entre la última respuesta OK y el fallo, más reconocimiento."
              phase="Fase 3"
            />
          }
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
