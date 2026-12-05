export type MonitorStatus = 'Unknown' | 'Up' | 'Degraded' | 'Down';
export type TeamRole = 'Admin' | 'Member';

export interface UserProfile {
  id: string;
  email: string;
  displayName: string;
  quietHoursStart?: string | null;
  quietHoursEnd?: string | null;
  timeZoneId?: string | null;
}

export interface TeamMembership {
  teamId: string;
  teamName: string;
  role: TeamRole;
}

export interface PendingInvitation {
  id: string;
  teamId: string;
  teamName: string;
  role: TeamRole;
  expiresAtUtc: string;
}

export interface MeResponse {
  user: UserProfile;
  teams: TeamMembership[];
  pendingInvitations: PendingInvitation[];
}

export interface MonitorSummary {
  id: string;
  projectId: string;
  projectName?: string;
  name: string;
  method: string;
  url: string;
  intervalSeconds: number;
  isPaused: boolean;
  status: MonitorStatus;
  lastCheckedAtUtc?: string | null;
  lastLatencyMs?: number | null;
  sslDaysRemaining?: number | null;
}

export interface IncidentSummary {
  id: string;
  monitorId: string;
  monitorName: string;
  status: 'Open' | 'Acknowledged' | 'Resolved';
  startedAtUtc: string;
  resolvedAtUtc?: string | null;
  summary: string;
}

export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
}
