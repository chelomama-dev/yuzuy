/** `pending`: not paused and no check yet. */
export type MonitorStatus = 'pending' | 'up' | 'degraded' | 'down' | 'paused';
export type CheckStatus = 'up' | 'degraded' | 'down';
export type TeamRole = 'admin' | 'member';
export type AssertionType =
  | 'statusCode'
  | 'jsonPath'
  | 'regex'
  | 'header'
  | 'maxLatencyMs'
  | 'minSslDays';
export type AssertionOperator =
  | 'equals'
  | 'notEquals'
  | 'contains'
  | 'matches'
  | 'lessThanOrEqual'
  | 'greaterThanOrEqual'
  | 'exists';

export interface TeamMembership {
  teamId: string;
  name: string;
  role: TeamRole;
  memberCount: number;
}

export interface PendingInvitation {
  invitationId: string;
  team: {
    teamId: string;
    name: string;
  };
  invitedBy: string | null;
  expiresAt: string;
}

export interface MeResponse {
  userId: string;
  displayName: string | null;
  email: string | null;
  /** `null` until chosen; the app then sends the browser language once. */
  language: 'en' | 'es' | null;
  /** `"UTC"` until chosen. */
  timeZone: string;
  /** `false` until a time zone is set; the app then sends the browser one once. */
  timeZoneChosen: boolean;
  quietHoursStart: string | null;
  quietHoursEnd: string | null;
  emailAlertsEnabled: boolean;
  teams: TeamMembership[];
  invitations: PendingInvitation[];
}

/** Every field is optional: omitted fields keep their value. */
export interface UpdateMeRequest {
  language?: 'en' | 'es';
  timeZone?: string;
  quietHoursStart?: string | null;
  quietHoursEnd?: string | null;
  emailAlertsEnabled?: boolean;
}

export interface TeamMember {
  userId: string;
  displayName: string | null;
  email: string | null;
  role: TeamRole;
  joinedAt: string;
}

export interface TeamDetail {
  teamId: string;
  name: string;
  createdAt: string;
  members: TeamMember[];
}

export interface TeamInvitation {
  invitationId: string;
  email: string;
  invitedBy: string | null;
  createdAt: string;
  expiresAt: string;
}

export interface ProjectSummary {
  projectId: string;
  name: string;
  /** HTTP monitors only. */
  monitorCount: number;
  heartbeatCount: number;
  createdAt: string;
}

/** Watches a job that has no URL: it goes down when the job doesn't call `pingPath` in time. */
export interface HeartbeatSummary {
  monitorId: string;
  projectId: string | null;
  name: string;
  periodSeconds: number;
  graceSeconds: number;
  status: MonitorStatus;
  isPaused: boolean;
  lastPingAt: string | null;
  /** `null` unless it is up. */
  nextPingDueAt: string | null;
  createdAt: string;
}

export interface HeartbeatDetail extends HeartbeatSummary {
  /** Relative to the API. A credential; `null` when it can't be read and has to be renewed. */
  pingPath: string | null;
}

export interface CreateHeartbeatRequest {
  projectId: string | null;
  name: string;
  periodSeconds: number;
  graceSeconds: number;
}

export type UpdateHeartbeatRequest = Partial<CreateHeartbeatRequest> & { isPaused?: boolean };

export interface HeartbeatEvent {
  eventId: number;
  occurredAt: string;
  status: CheckStatus;
  errorSummary: string | null;
}

export interface MonitorSummary {
  monitorId: string;
  projectId: string | null;
  name: string;
  url: string;
  httpMethod: string;
  intervalSeconds: number;
  timeoutMs: number;
  status: MonitorStatus;
  isPaused: boolean;
  lastCheckedAt: string | null;
  lastTotalMs: number | null;
  uptime24hPercent: number | null;
  sslDaysRemaining: number | null;
  createdAt: string;
}

export interface MonitorAssertion {
  assertionId: string;
  type: AssertionType;
  target: string | null;
  operator: AssertionOperator;
  expectedValue: string | null;
  severity: 'degraded' | 'down';
}

export interface AssertionInput {
  type: AssertionType;
  target: string | null;
  operator: AssertionOperator;
  expectedValue: string | null;
  severity: 'degraded' | 'down';
}

export interface CreateMonitorRequest {
  projectId: string | null;
  name: string;
  url: string;
  httpMethod: string;
  headers: Record<string, string> | null;
  body: string | null;
  intervalSeconds: number;
  timeoutMs: number;
  assertions: AssertionInput[];
}

export interface UpdateMonitorRequest {
  projectId?: string | null;
  name?: string;
  url?: string;
  httpMethod?: string;
  headers?: Record<string, string>;
  body?: string | null;
  intervalSeconds?: number;
  timeoutMs?: number;
  isPaused?: boolean;
  assertions?: AssertionInput[];
}

export interface MonitorDetail extends MonitorSummary {
  headerNames: string[];
  hasBody: boolean;
  sslIssuer: string | null;
  sslExpiresAt: string | null;
  assertions: MonitorAssertion[];
}

export interface CheckResult {
  checkResultId: number;
  monitorId: string;
  executedAt: string;
  status: CheckStatus;
  httpStatusCode: number | null;
  dnsMs: number | null;
  tcpMs: number | null;
  tlsMs: number | null;
  ttfbMs: number | null;
  totalMs: number | null;
  sslDaysRemaining: number | null;
  errorSummary: string | null;
}

export interface HourlyStatBucket {
  bucketStart: string;
  totalChecks: number;
  upChecks: number;
  degradedChecks: number;
  downChecks: number;
  uptimePercent: number;
  avgTotalMs: number;
  p95TotalMs: number;
  maxTotalMs: number;
}

export interface MonitorStatsResponse {
  monitorId: string;
  hours: number;
  buckets: HourlyStatBucket[];
}

export interface IncidentSummary {
  incidentId: string;
  monitorId: string;
  monitorName: string;
  monitorKind: 'http' | 'heartbeat';
  status: 'open' | 'resolved';
  severity: 'down' | 'degraded';
  errorSummary: string | null;
  startedAt: string;
  resolvedAt: string | null;
  acknowledgedAt: string | null;
  acknowledgedBy: {
    userId: string;
    displayName: string | null;
  } | null;
}

export interface IncidentSnapshot {
  capturedAt: string;
  httpStatusCode: number | null;
  headers: Record<string, string>;
  body: string;
  bodyTruncated: boolean;
}

export interface IncidentDetail extends IncidentSummary {
  /** Empty for heartbeats. */
  monitorUrl: string;
  lastOkSnapshot: IncidentSnapshot | null;
  failureSnapshot: IncidentSnapshot | null;
}

export type AccessTokenScope = 'read' | 'write';

export interface AccessToken {
  tokenId: string;
  name: string;
  scope: AccessTokenScope;
  createdAt: string;
  expiresAt: string;
  lastUsedAt: string | null;
}

export interface CreateAccessTokenRequest {
  name: string;
  scope: AccessTokenScope;
  expiresInDays: number;
}

/** The only response that carries the token itself. */
export interface CreatedAccessToken extends Omit<AccessToken, 'lastUsedAt'> {
  token: string;
}

export type AlertChannelKind = 'discord' | 'slack' | 'webhook';

/** The URL is a credential, so the API only says its host. */
export interface AlertChannel {
  channelId: string;
  kind: AlertChannelKind;
  name: string;
  host: string;
  language: 'en' | 'es';
  createdAt: string;
  lastSentAt: string | null;
  lastError: string | null;
  isDisabled: boolean;
}

export interface CreateAlertChannelRequest {
  kind: AlertChannelKind;
  name: string;
  url: string;
  language: 'en' | 'es';
}

/** The only response with the signing secret; `null` except for generic webhooks. */
export interface CreatedAlertChannel {
  channel: AlertChannel;
  signingSecret: string | null;
}

export interface AlertChannelTest {
  delivered: boolean;
  error: string | null;
}

export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  /** Field errors of a `400`, keyed like `assertions[0].target`. */
  errors?: Record<string, string[]>;
}
