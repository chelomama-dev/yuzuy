/** `pending`: not paused and no check yet (docs/api.md). */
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
  /** `null` until chosen; the app then sends the browser language once (ADR 0010). */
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

/** Every field is optional: omitted fields keep their value (docs/api.md). */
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
  monitorCount: number;
  createdAt: string;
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
  monitorUrl: string;
  lastOkSnapshot: IncidentSnapshot | null;
  failureSnapshot: IncidentSnapshot | null;
}

export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  /** Field errors of a `400`, keyed like `assertions[0].target`. */
  errors?: Record<string, string[]>;
}
