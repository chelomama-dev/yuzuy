/// Example API payloads.
library;

const teamId = '0c9a7e52-3b1f-4d6a-8e2c-1f2a3b4c5d6e';
const monitorId = '7c6d5e4f-3a2b-4c1d-8e9f-0a1b2c3d4e5f';
const projectId = '3a7b2c1d-4e5f-4a6b-8c9d-0e1f2a3b4c5d';
const invitationId = '9e8d7c6b-5a4f-4e3d-2c1b-0a9f8e7d6c5b';
const incidentId = '4a3b2c1d-5e6f-4a7b-8c9d-0e1f2a3b4c5d';

const meJson = <String, Object?>{
  'userId': '6b1d2c8e-5f0a-4c1e-9a7b-2d3e4f5a6b7c',
  'displayName': 'Ada Lovelace',
  'email': 'ada@getyuzuy.com',
  'language': 'es',
  'timeZone': 'Europe/Madrid',
  'timeZoneChosen': true,
  'quietHoursStart': '23:00',
  'quietHoursEnd': '07:30',
  'teams': [
    {'teamId': teamId, 'name': 'Core API', 'role': 'admin', 'memberCount': 3},
  ],
  'invitations': [
    {
      'invitationId': invitationId,
      'team': {
        'teamId': '1d2e3f4a-5b6c-4d7e-8f9a-0b1c2d3e4f5a',
        'name': 'Staging',
      },
      'invitedBy': 'Grace',
      'expiresAt': '2026-12-07T16:00:00Z',
    },
  ],
};

const teamJson = <String, Object?>{
  'teamId': teamId,
  'name': 'Core API',
  'createdAt': '2026-11-30T16:00:00Z',
  'members': [
    {
      'userId': '6b1d2c8e-5f0a-4c1e-9a7b-2d3e4f5a6b7c',
      'displayName': 'Ada Lovelace',
      'email': 'ada@getyuzuy.com',
      'role': 'admin',
      'joinedAt': '2026-11-30T16:00:00Z',
    },
  ],
};

const projectsJson = <String, Object?>{
  'projects': [
    {
      'projectId': projectId,
      'name': 'Producción',
      'monitorCount': 4,
      'heartbeatCount': 1,
      'createdAt': '2026-11-30T16:00:00Z',
    },
  ],
};

const monitorSummaryJson = <String, Object?>{
  'monitorId': monitorId,
  'projectId': projectId,
  'name': 'API Pagos /health',
  'url': 'https://api.example.com/health',
  'httpMethod': 'GET',
  'intervalSeconds': 60,
  'timeoutMs': 10000,
  'status': 'up',
  'isPaused': false,
  'lastCheckedAt': '2026-11-30T18:00:00Z',
  'lastTotalMs': 142,
  'uptime24hPercent': 99.9,
  'sslDaysRemaining': 45,
  'createdAt': '2026-11-30T16:00:00Z',
};

const monitorDetailJson = <String, Object?>{
  ...monitorSummaryJson,
  'headerNames': ['Authorization'],
  'hasBody': false,
  'sslIssuer': "CN=R11, O=Let's Encrypt, C=US",
  'sslExpiresAt': '2027-01-14T18:00:00Z',
  'assertions': [
    {
      'assertionId': '8f7e6d5c-4b3a-4c2d-9e1f-0a1b2c3d4e5f',
      'type': 'statusCode',
      'target': null,
      'operator': 'equals',
      'expectedValue': '200',
      'severity': 'down',
    },
  ],
};

const checkJson = <String, Object?>{
  'checkResultId': 1042,
  'monitorId': monitorId,
  'executedAt': '2026-11-30T18:05:00Z',
  'status': 'up',
  'httpStatusCode': 200,
  'dnsMs': 12,
  'tcpMs': 18,
  'tlsMs': 34,
  'ttfbMs': 68,
  'totalMs': 142,
  'sslDaysRemaining': 45,
  'errorSummary': null,
};

const heartbeatSummaryJson = <String, Object?>{
  'monitorId': monitorId,
  'projectId': projectId,
  'name': 'Nightly backup',
  'periodSeconds': 86400,
  'graceSeconds': 1800,
  'status': 'up',
  'isPaused': false,
  'lastPingAt': '2026-11-30T03:00:00Z',
  'nextPingDueAt': '2026-12-01T03:30:00Z',
  'createdAt': '2026-11-20T16:00:00Z',
};

const heartbeatDetailJson = <String, Object?>{
  ...heartbeatSummaryJson,
  'pingPath': '/hb/example-token',
};

const heartbeatEventJson = <String, Object?>{
  'eventId': 77,
  'occurredAt': '2026-11-30T03:35:00Z',
  'status': 'down',
  'errorSummary': 'No ping arrived in time.',
};

const incidentSummaryJson = <String, Object?>{
  'incidentId': incidentId,
  'monitorId': monitorId,
  'monitorName': 'Checkout API',
  'monitorKind': 'http',
  'status': 'open',
  'severity': 'down',
  'errorSummary': 'HTTP status was 503, expected 200.',
  'startedAt': '2026-12-01T14:10:00Z',
  'resolvedAt': null,
  'acknowledgedAt': '2026-12-01T14:12:30Z',
  'acknowledgedBy': {
    'userId': '6b1d2c8e-5f0a-4c1e-9a7b-2d3e4f5a6b7c',
    'displayName': 'Ada Lovelace',
  },
};

const incidentDetailJson = <String, Object?>{
  'incidentId': incidentId,
  'monitorId': monitorId,
  'monitorName': 'Checkout API',
  'monitorKind': 'http',
  'monitorUrl': 'https://api.example.com/v1/checkout/health',
  'status': 'open',
  'severity': 'down',
  'errorSummary': 'HTTP status was 503, expected 200.',
  'startedAt': '2026-12-01T14:10:00Z',
  'resolvedAt': null,
  'acknowledgedAt': null,
  'acknowledgedBy': null,
  'lastOkSnapshot': {
    'capturedAt': '2026-12-01T14:09:00Z',
    'httpStatusCode': 200,
    'headers': {'content-type': 'application/json', 'x-region': 'westeurope'},
    'body': '{"status":"ok","db":"connected"}',
    'bodyTruncated': false,
  },
  'failureSnapshot': {
    'capturedAt': '2026-12-01T14:10:00Z',
    'httpStatusCode': 503,
    'headers': {'content-type': 'application/json', 'retry-after': '30'},
    'body': '{"status":"error","code":"DB_POOL_EXHAUSTED"}',
    'bodyTruncated': false,
  },
};

const alertChannelJson = <String, Object?>{
  'channelId': '2b3c4d5e-6f7a-4b8c-9d0e-1f2a3b4c5d6e',
  'kind': 'discord',
  'name': '#ops',
  'host': 'discord.com',
  'language': 'en',
  'createdAt': '2026-12-31T12:00:00Z',
  'lastSentAt': '2026-12-31T14:00:00Z',
  'lastError': null,
  'isDisabled': false,
};
