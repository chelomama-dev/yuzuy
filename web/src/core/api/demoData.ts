import type {
  CheckResult,
  AccessToken,
  AlertChannel,
  HeartbeatDetail,
  HeartbeatEvent,
  HourlyStatBucket,
  IncidentDetail,
  MeResponse,
  MonitorDetail,
  ProjectSummary,
  TeamDetail,
  TeamInvitation,
} from './types';

const now = Date.now();
const min = 60_000;
const hour = 3_600_000;
const day = 86_400_000;

export const demoMeResponse: MeResponse = {
  userId: '00000000-0000-0000-0000-000000000001',
  displayName: 'Equipo Demo',
  email: 'demo@getyuzuy.com',
  // Like a brand-new account: the app fills these in from the browser.
  language: null,
  timeZone: 'UTC',
  timeZoneChosen: false,
  quietHoursStart: '23:00',
  quietHoursEnd: '07:30',
  emailAlertsEnabled: true,
  teams: [
    {
      teamId: '11111111-1111-1111-1111-111111111111',
      name: 'Core Platform',
      role: 'admin',
      memberCount: 4,
    },
    {
      teamId: '22222222-2222-2222-2222-222222222222',
      name: 'Pagos & Checkout',
      role: 'member',
      memberCount: 2,
    },
  ],
  invitations: [
    {
      invitationId: 'inv-me-1',
      team: {
        teamId: '33333333-3333-3333-3333-333333333333',
        name: 'Observabilidad SRE',
      },
      invitedBy: 'Ada Lovelace',
      expiresAt: new Date(now + 6 * day).toISOString(),
    },
  ],
};

export const demoTeamDetails: Record<string, TeamDetail> = {
  '11111111-1111-1111-1111-111111111111': {
    teamId: '11111111-1111-1111-1111-111111111111',
    name: 'Core Platform',
    createdAt: new Date(now - 60 * day).toISOString(),
    members: [
      {
        userId: '00000000-0000-0000-0000-000000000001',
        displayName: 'Equipo Demo',
        email: 'demo@getyuzuy.com',
        role: 'admin',
        joinedAt: new Date(now - 60 * day).toISOString(),
      },
      {
        userId: '00000000-0000-0000-0000-000000000002',
        displayName: 'Lucía Fernández',
        email: 'lucia@getyuzuy.com',
        role: 'member',
        joinedAt: new Date(now - 22 * day).toISOString(),
      },
    ],
  },
  '22222222-2222-2222-2222-222222222222': {
    teamId: '22222222-2222-2222-2222-222222222222',
    name: 'Pagos & Checkout',
    createdAt: new Date(now - 40 * day).toISOString(),
    members: [
      {
        userId: '00000000-0000-0000-0000-000000000003',
        displayName: 'Carlos Ruiz',
        email: 'carlos@getyuzuy.com',
        role: 'admin',
        joinedAt: new Date(now - 40 * day).toISOString(),
      },
      {
        userId: '00000000-0000-0000-0000-000000000001',
        displayName: 'Equipo Demo',
        email: 'demo@getyuzuy.com',
        role: 'member',
        joinedAt: new Date(now - 10 * day).toISOString(),
      },
    ],
  },
};

export const demoTeamInvitations: Record<string, TeamInvitation[]> = {
  '11111111-1111-1111-1111-111111111111': [
    {
      invitationId: 'tinv-1',
      email: 'backend@getyuzuy.com',
      invitedBy: 'Equipo Demo',
      createdAt: new Date(now - 2 * day).toISOString(),
      expiresAt: new Date(now + 5 * day).toISOString(),
    },
  ],
  '22222222-2222-2222-2222-222222222222': [],
};

export const demoProjectsByTeam: Record<string, ProjectSummary[]> = {
  '11111111-1111-1111-1111-111111111111': [
    {
      projectId: 'p-1',
      name: 'API Producción',
      monitorCount: 2,
      heartbeatCount: 1,
      createdAt: new Date(now - 30 * day).toISOString(),
    },
    {
      projectId: 'p-2',
      name: 'Webhooks',
      monitorCount: 1,
      heartbeatCount: 0,
      createdAt: new Date(now - 14 * day).toISOString(),
    },
  ],
  '22222222-2222-2222-2222-222222222222': [
    {
      projectId: 'p-3',
      name: 'Checkout',
      monitorCount: 1,
      heartbeatCount: 0,
      createdAt: new Date(now - 20 * day).toISOString(),
    },
  ],
};

export const demoMonitorDetailsByTeam: Record<string, MonitorDetail[]> = {
  '11111111-1111-1111-1111-111111111111': [
    {
      monitorId: 'm-1',
      projectId: 'p-1',
      name: 'Auth & Token Health',
      url: 'https://api.example.dev/v1/health',
      httpMethod: 'GET',
      headerNames: ['Authorization', 'X-Client-Id'],
      hasBody: false,
      intervalSeconds: 300,
      timeoutMs: 10000,
      status: 'up',
      isPaused: false,
      lastCheckedAt: new Date(now - 42_000).toISOString(),
      lastTotalMs: 142,
      uptime24hPercent: 99.95,
      sslDaysRemaining: 64,
      sslIssuer: "CN=R11, O=Let's Encrypt, C=US",
      sslExpiresAt: new Date(now + 64 * day).toISOString(),
      createdAt: new Date(now - 30 * day).toISOString(),
      assertions: [
        {
          assertionId: 'a-1',
          type: 'statusCode',
          target: null,
          operator: 'equals',
          expectedValue: '200',
          severity: 'down',
        },
        {
          assertionId: 'a-2',
          type: 'jsonPath',
          target: '$.status',
          operator: 'equals',
          expectedValue: 'ok',
          severity: 'down',
        },
        {
          assertionId: 'a-3',
          type: 'maxLatencyMs',
          target: null,
          operator: 'lessThanOrEqual',
          expectedValue: '500',
          severity: 'degraded',
        },
      ],
    },
    {
      monitorId: 'm-2',
      projectId: 'p-1',
      name: 'Catálogo GraphQL',
      url: 'https://api.example.dev/graphql',
      httpMethod: 'POST',
      headerNames: ['Content-Type', 'Authorization'],
      hasBody: true,
      intervalSeconds: 300,
      timeoutMs: 10000,
      status: 'degraded',
      isPaused: false,
      lastCheckedAt: new Date(now - 95_000).toISOString(),
      lastTotalMs: 842,
      uptime24hPercent: 98.4,
      sslDaysRemaining: 11,
      sslIssuer: "CN=R11, O=Let's Encrypt, C=US",
      sslExpiresAt: new Date(now + 11 * day).toISOString(),
      createdAt: new Date(now - 25 * day).toISOString(),
      assertions: [
        {
          assertionId: 'a-4',
          type: 'statusCode',
          target: null,
          operator: 'equals',
          expectedValue: '200',
          severity: 'down',
        },
        {
          assertionId: 'a-5',
          type: 'maxLatencyMs',
          target: null,
          operator: 'lessThanOrEqual',
          expectedValue: '600',
          severity: 'degraded',
        },
        {
          assertionId: 'a-6',
          type: 'minSslDays',
          target: null,
          operator: 'greaterThanOrEqual',
          expectedValue: '14',
          severity: 'degraded',
        },
      ],
    },
    {
      monitorId: 'm-3',
      projectId: 'p-2',
      name: 'Stripe Webhook Receiver',
      url: 'https://hooks.example.dev/stripe',
      httpMethod: 'POST',
      headerNames: ['X-Webhook-Signature'],
      hasBody: true,
      intervalSeconds: 300,
      timeoutMs: 10000,
      status: 'down',
      isPaused: false,
      lastCheckedAt: new Date(now - 28_000).toISOString(),
      lastTotalMs: 2150,
      uptime24hPercent: 91.2,
      sslDaysRemaining: 52,
      sslIssuer: 'CN=WE1, O=Google Trust Services, C=US',
      sslExpiresAt: new Date(now + 52 * day).toISOString(),
      createdAt: new Date(now - 14 * day).toISOString(),
      assertions: [
        {
          assertionId: 'a-7',
          type: 'statusCode',
          target: null,
          operator: 'equals',
          expectedValue: '200',
          severity: 'down',
        },
      ],
    },
  ],
  '22222222-2222-2222-2222-222222222222': [
    {
      monitorId: 'm-4',
      projectId: 'p-3',
      name: 'Checkout Session API',
      url: 'https://checkout.example.dev/status',
      httpMethod: 'GET',
      headerNames: [],
      hasBody: false,
      intervalSeconds: 300,
      timeoutMs: 10000,
      status: 'up',
      isPaused: false,
      lastCheckedAt: new Date(now - 18_000).toISOString(),
      lastTotalMs: 96,
      uptime24hPercent: 100,
      sslDaysRemaining: 81,
      sslIssuer: "CN=R11, O=Let's Encrypt, C=US",
      sslExpiresAt: new Date(now + 81 * day).toISOString(),
      createdAt: new Date(now - 20 * day).toISOString(),
      assertions: [
        {
          assertionId: 'a-8',
          type: 'statusCode',
          target: null,
          operator: 'equals',
          expectedValue: '200',
          severity: 'down',
        },
      ],
    },
  ],
};

export const demoChecksByMonitor: Record<string, CheckResult[]> = {
  'm-1': [
    {
      checkResultId: 105,
      monitorId: 'm-1',
      executedAt: new Date(now - 42_000).toISOString(),
      status: 'up',
      httpStatusCode: 200,
      dnsMs: 11,
      tcpMs: 19,
      tlsMs: 36,
      ttfbMs: 64,
      totalMs: 142,
      sslDaysRemaining: 64,
      errorSummary: null,
    },
    {
      checkResultId: 104,
      monitorId: 'm-1',
      executedAt: new Date(now - 5 * min - 42_000).toISOString(),
      status: 'up',
      httpStatusCode: 200,
      dnsMs: 10,
      tcpMs: 18,
      tlsMs: 33,
      ttfbMs: 58,
      totalMs: 129,
      sslDaysRemaining: 64,
      errorSummary: null,
    },
    {
      checkResultId: 103,
      monitorId: 'm-1',
      executedAt: new Date(now - 10 * min - 42_000).toISOString(),
      status: 'up',
      httpStatusCode: 200,
      dnsMs: 13,
      tcpMs: 22,
      tlsMs: 39,
      ttfbMs: 71,
      totalMs: 158,
      sslDaysRemaining: 64,
      errorSummary: null,
    },
  ],
  'm-2': [
    {
      checkResultId: 205,
      monitorId: 'm-2',
      executedAt: new Date(now - 95_000).toISOString(),
      status: 'degraded',
      httpStatusCode: 200,
      dnsMs: 14,
      tcpMs: 25,
      tlsMs: 48,
      ttfbMs: 710,
      totalMs: 842,
      sslDaysRemaining: 11,
      errorSummary: 'MaxLatencyMs LessThan 600 failed: the actual value was 842.',
    },
    {
      checkResultId: 204,
      monitorId: 'm-2',
      executedAt: new Date(now - 6 * min).toISOString(),
      status: 'up',
      httpStatusCode: 200,
      dnsMs: 12,
      tcpMs: 21,
      tlsMs: 42,
      ttfbMs: 310,
      totalMs: 412,
      sslDaysRemaining: 11,
      errorSummary: null,
    },
  ],
  'm-3': [
    {
      checkResultId: 305,
      monitorId: 'm-3',
      executedAt: new Date(now - 28_000).toISOString(),
      status: 'down',
      httpStatusCode: 502,
      dnsMs: 15,
      tcpMs: 28,
      tlsMs: 51,
      ttfbMs: 2010,
      totalMs: 2150,
      sslDaysRemaining: 52,
      errorSummary: 'StatusCode Equals 200 failed: the actual value was 502.',
    },
    {
      checkResultId: 304,
      monitorId: 'm-3',
      executedAt: new Date(now - 5 * min).toISOString(),
      status: 'down',
      httpStatusCode: 502,
      dnsMs: 16,
      tcpMs: 26,
      tlsMs: 49,
      ttfbMs: 1880,
      totalMs: 2020,
      sslDaysRemaining: 52,
      errorSummary: 'StatusCode Equals 200 failed: the actual value was 502.',
    },
  ],
  'm-4': [
    {
      checkResultId: 405,
      monitorId: 'm-4',
      executedAt: new Date(now - 18_000).toISOString(),
      status: 'up',
      httpStatusCode: 200,
      dnsMs: 8,
      tcpMs: 14,
      tlsMs: 26,
      ttfbMs: 41,
      totalMs: 96,
      sslDaysRemaining: 81,
      errorSummary: null,
    },
  ],
};

export function buildDemoStatsBuckets(monitorId: string, hours: number): HourlyStatBucket[] {
  const baseMs = monitorId === 'm-3' ? 420 : monitorId === 'm-2' ? 520 : 135;
  const buckets: HourlyStatBucket[] = [];

  for (let i = hours - 1; i >= 0; i--) {
    const jitter = ((i * 37) % 90) - 30;
    const isIncidentBucket = monitorId === 'm-3' && i === 0;
    const isDegradedBucket = monitorId === 'm-2' && i <= 1;
    const avg = Math.max(45, baseMs + jitter + (isIncidentBucket ? 1400 : isDegradedBucket ? 260 : 0));
    buckets.push({
      bucketStart: new Date(now - i * hour).toISOString(),
      totalChecks: 12,
      upChecks: isIncidentBucket ? 6 : isDegradedBucket ? 10 : 12,
      degradedChecks: isDegradedBucket ? 2 : 0,
      downChecks: isIncidentBucket ? 6 : 0,
      uptimePercent: isIncidentBucket ? 50 : isDegradedBucket ? 91.7 : 100,
      avgTotalMs: avg,
      p95TotalMs: Math.round(avg * 1.35),
      maxTotalMs: Math.round(avg * 1.65),
    });
  }

  return buckets;
}

export const demoAlertChannelsByTeam: Record<string, AlertChannel[]> = {
  '11111111-1111-1111-1111-111111111111': [
    {
      channelId: 'ac-1',
      kind: 'discord',
      name: '#ops',
      host: 'discord.com',
      language: 'en',
      createdAt: new Date(now - 20 * day).toISOString(),
      lastSentAt: new Date(now - 3 * hour).toISOString(),
      lastError: null,
      isDisabled: false,
    },
  ],
};

export const demoAccessTokensByTeam: Record<string, AccessToken[]> = {
  '11111111-1111-1111-1111-111111111111': [
    {
      tokenId: 'at-1',
      name: 'GitHub Actions',
      scope: 'read',
      createdAt: new Date(now - 30 * day).toISOString(),
      expiresAt: new Date(now + 60 * day).toISOString(),
      lastUsedAt: new Date(now - 2 * hour).toISOString(),
    },
  ],
};

export const demoHeartbeatsByTeam: Record<string, HeartbeatDetail[]> = {
  '11111111-1111-1111-1111-111111111111': [
    {
      monitorId: 'h-1',
      projectId: 'p-1',
      name: 'Backup nocturno',
      periodSeconds: 86400,
      graceSeconds: 1800,
      status: 'up',
      isPaused: false,
      lastPingAt: new Date(now - 9 * hour).toISOString(),
      nextPingDueAt: new Date(now + 15.5 * hour).toISOString(),
      createdAt: new Date(now - 20 * day).toISOString(),
      pingPath: '/hb/demo-backup-token',
    },
    {
      monitorId: 'h-2',
      projectId: null,
      name: 'Sincronización de facturas',
      periodSeconds: 3600,
      graceSeconds: 300,
      status: 'down',
      isPaused: false,
      lastPingAt: new Date(now - 100 * min).toISOString(),
      nextPingDueAt: null,
      createdAt: new Date(now - 12 * day).toISOString(),
      pingPath: '/hb/demo-invoices-token',
    },
  ],
  '22222222-2222-2222-2222-222222222222': [],
};

export const demoHeartbeatEvents: Record<string, HeartbeatEvent[]> = {
  'h-1': [0, 1, 2].map((i) => ({
    eventId: 803 - i,
    occurredAt: new Date(now - 9 * hour - i * day).toISOString(),
    status: 'up',
    errorSummary: null,
  })),
  'h-2': [
    {
      eventId: 812,
      occurredAt: new Date(now - 35 * min).toISOString(),
      status: 'down',
      errorSummary: 'No ping arrived in time.',
    },
    { eventId: 811, occurredAt: new Date(now - 100 * min).toISOString(), status: 'up', errorSummary: null },
  ],
};

export const demoIncidentsByTeam: Record<string, IncidentDetail[]> = {
  '11111111-1111-1111-1111-111111111111': [
    {
      incidentId: 'inc-1',
      monitorId: 'm-3',
      monitorName: 'Stripe Webhook Receiver',
      monitorKind: 'http',
      monitorUrl: 'https://hooks.example.dev/stripe',
      status: 'open',
      severity: 'down',
      errorSummary: 'StatusCode Equals 200 failed: the actual value was 502.',
      startedAt: new Date(now - 14 * min).toISOString(),
      resolvedAt: null,
      acknowledgedAt: null,
      acknowledgedBy: null,
      lastOkSnapshot: {
        capturedAt: new Date(now - 19 * min).toISOString(),
        httpStatusCode: 200,
        headers: {
          'content-type': 'application/json; charset=utf-8',
          'x-region': 'francecentral',
        },
        body: JSON.stringify({ status: 'ok', processed: true, version: '2.4.1' }, null, 2),
        bodyTruncated: false,
      },
      failureSnapshot: {
        capturedAt: new Date(now - 14 * min).toISOString(),
        httpStatusCode: 502,
        headers: {
          'content-type': 'application/json; charset=utf-8',
          'retry-after': '30',
        },
        body: JSON.stringify(
          { status: 'error', code: 'UPSTREAM_TIMEOUT', message: 'Worker pool exhausted' },
          null,
          2,
        ),
        bodyTruncated: false,
      },
    },
    {
      incidentId: 'inc-2',
      monitorId: 'm-2',
      monitorName: 'Catálogo GraphQL',
      monitorKind: 'http',
      monitorUrl: 'https://api.example.dev/graphql',
      status: 'resolved',
      severity: 'degraded',
      errorSummary: 'MaxLatencyMs LessThan 600 failed: the actual value was 842.',
      startedAt: new Date(now - 3 * hour).toISOString(),
      resolvedAt: new Date(now - 2 * hour).toISOString(),
      acknowledgedAt: new Date(now - 2.5 * hour).toISOString(),
      acknowledgedBy: {
        userId: '00000000-0000-0000-0000-000000000001',
        displayName: 'Equipo Demo',
      },
      lastOkSnapshot: {
        capturedAt: new Date(now - 3.1 * hour).toISOString(),
        httpStatusCode: 200,
        headers: { 'content-type': 'application/json' },
        body: JSON.stringify({ data: { catalog: { total: 420 } } }, null, 2),
        bodyTruncated: false,
      },
      failureSnapshot: {
        capturedAt: new Date(now - 3 * hour).toISOString(),
        httpStatusCode: 200,
        headers: { 'content-type': 'application/json', 'x-cache': 'MISS' },
        body: JSON.stringify({ data: { catalog: { total: 420 } }, extensions: { slowQuery: true } }, null, 2),
        bodyTruncated: false,
      },
    },
    {
      incidentId: 'inc-3',
      monitorId: 'h-2',
      monitorName: 'Sincronización de facturas',
      monitorKind: 'heartbeat',
      monitorUrl: '',
      status: 'open',
      severity: 'down',
      errorSummary: 'No ping arrived in time.',
      startedAt: new Date(now - 35 * min).toISOString(),
      resolvedAt: null,
      acknowledgedAt: null,
      acknowledgedBy: null,
      lastOkSnapshot: null,
      failureSnapshot: null,
    },
  ],
  '22222222-2222-2222-2222-222222222222': [],
};
