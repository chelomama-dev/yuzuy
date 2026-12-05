import type { IncidentSummary, MeResponse, MonitorSummary } from './types';

export const demoMeResponse: MeResponse = {
  user: {
    id: '00000000-0000-0000-0000-000000000001',
    email: 'demo@getyuzuy.com',
    displayName: 'Equipo Demo',
    timeZoneId: 'Europe/Madrid',
  },
  teams: [
    {
      teamId: '11111111-1111-1111-1111-111111111111',
      teamName: 'Core Platform',
      role: 'Admin',
    },
    {
      teamId: '22222222-2222-2222-2222-222222222222',
      teamName: 'Pagos & Checkout',
      role: 'Member',
    },
  ],
  pendingInvitations: [],
};

export const demoMonitorsByTeam: Record<string, MonitorSummary[]> = {
  '11111111-1111-1111-1111-111111111111': [
    {
      id: 'm-1',
      projectId: 'p-1',
      projectName: 'API Producción',
      name: 'Auth & Token Health',
      method: 'GET',
      url: 'https://api.example.dev/v1/health',
      intervalSeconds: 60,
      isPaused: false,
      status: 'Up',
      lastCheckedAtUtc: new Date(Date.now() - 42_000).toISOString(),
      lastLatencyMs: 118,
      sslDaysRemaining: 64,
    },
    {
      id: 'm-2',
      projectId: 'p-1',
      projectName: 'API Producción',
      name: 'Catálogo GraphQL',
      method: 'POST',
      url: 'https://api.example.dev/graphql',
      intervalSeconds: 120,
      isPaused: false,
      status: 'Degraded',
      lastCheckedAtUtc: new Date(Date.now() - 95_000).toISOString(),
      lastLatencyMs: 842,
      sslDaysRemaining: 11,
    },
    {
      id: 'm-3',
      projectId: 'p-2',
      projectName: 'Webhooks',
      name: 'Stripe Webhook Receiver',
      method: 'POST',
      url: 'https://hooks.example.dev/stripe',
      intervalSeconds: 60,
      isPaused: false,
      status: 'Down',
      lastCheckedAtUtc: new Date(Date.now() - 28_000).toISOString(),
      lastLatencyMs: 2150,
      sslDaysRemaining: 52,
    },
  ],
  '22222222-2222-2222-2222-222222222222': [
    {
      id: 'm-4',
      projectId: 'p-3',
      projectName: 'Checkout',
      name: 'Checkout Session API',
      method: 'GET',
      url: 'https://checkout.example.dev/status',
      intervalSeconds: 60,
      isPaused: false,
      status: 'Up',
      lastCheckedAtUtc: new Date(Date.now() - 18_000).toISOString(),
      lastLatencyMs: 96,
      sslDaysRemaining: 81,
    },
  ],
};

export const demoIncidentsByTeam: Record<string, IncidentSummary[]> = {
  '11111111-1111-1111-1111-111111111111': [
    {
      id: 'inc-1',
      monitorId: 'm-3',
      monitorName: 'Stripe Webhook Receiver',
      status: 'Open',
      startedAtUtc: new Date(Date.now() - 14 * 60_000).toISOString(),
      summary: 'HTTP 502 Bad Gateway (se esperaba 200)',
    },
  ],
  '22222222-2222-2222-2222-222222222222': [],
};
