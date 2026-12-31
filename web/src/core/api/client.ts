import { appConfig } from '../config';
import { isNewServer } from '../isNewServer';
import i18n, { currentLanguage } from '../../i18n';
import {
  buildDemoStatsBuckets,
  demoAccessTokensByTeam,
  demoAlertChannelsByTeam,
  demoHeartbeatEvents,
  demoHeartbeatsByTeam,
  demoChecksByMonitor,
  demoIncidentsByTeam,
  demoMeResponse,
  demoMonitorDetailsByTeam,
  demoProjectsByTeam,
  demoTeamDetails,
  demoTeamInvitations,
} from './demoData';
import type {
  AccessToken,
  AlertChannel,
  AlertChannelTest,
  CheckResult,
  CreateAccessTokenRequest,
  CreateAlertChannelRequest,
  CreatedAccessToken,
  CreatedAlertChannel,
  CreateHeartbeatRequest,
  CreateMonitorRequest,
  HeartbeatDetail,
  HeartbeatEvent,
  HeartbeatSummary,
  IncidentDetail,
  IncidentSummary,
  MeResponse,
  MonitorDetail,
  MonitorStatsResponse,
  MonitorSummary,
  ProblemDetails,
  ProjectSummary,
  TeamDetail,
  TeamInvitation,
  TeamRole,
  UpdateHeartbeatRequest,
  UpdateMeRequest,
  UpdateMonitorRequest,
} from './types';

export class ApiError extends Error {
  readonly status: number;
  readonly problem?: ProblemDetails;

  constructor(status: number, message: string, problem?: ProblemDetails) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.problem = problem;
  }
}

export interface ApiClient {
  getMe(): Promise<MeResponse>;
  updateMe(payload: UpdateMeRequest): Promise<MeResponse>;
  deleteMe(): Promise<void>;
  getTeamDetail(teamId: string): Promise<TeamDetail>;
  createTeam(name: string): Promise<TeamDetail>;
  renameTeam(teamId: string, name: string): Promise<TeamDetail>;
  updateMemberRole(teamId: string, userId: string, role: TeamRole): Promise<void>;
  removeMember(teamId: string, userId: string): Promise<void>;
  getTeamInvitations(teamId: string): Promise<TeamInvitation[]>;
  createTeamInvitation(teamId: string, email: string): Promise<TeamInvitation>;
  deleteTeamInvitation(teamId: string, invitationId: string): Promise<void>;
  acceptInvitation(invitationId: string): Promise<TeamDetail>;
  declineInvitation(invitationId: string): Promise<void>;
  getAccessTokens(teamId: string): Promise<AccessToken[]>;
  createAccessToken(teamId: string, payload: CreateAccessTokenRequest): Promise<CreatedAccessToken>;
  revokeAccessToken(teamId: string, tokenId: string): Promise<void>;
  getAlertChannels(teamId: string): Promise<AlertChannel[]>;
  createAlertChannel(teamId: string, payload: CreateAlertChannelRequest): Promise<CreatedAlertChannel>;
  testAlertChannel(teamId: string, channelId: string): Promise<AlertChannelTest>;
  deleteAlertChannel(teamId: string, channelId: string): Promise<void>;
  getProjects(teamId: string): Promise<ProjectSummary[]>;
  createProject(teamId: string, name: string): Promise<ProjectSummary>;
  deleteProject(teamId: string, projectId: string): Promise<void>;
  getMonitors(teamId: string): Promise<MonitorSummary[]>;
  getMonitor(teamId: string, monitorId: string): Promise<MonitorDetail>;
  createMonitor(teamId: string, payload: CreateMonitorRequest): Promise<MonitorDetail>;
  updateMonitor(
    teamId: string,
    monitorId: string,
    payload: UpdateMonitorRequest,
  ): Promise<MonitorDetail>;
  deleteMonitor(teamId: string, monitorId: string): Promise<void>;
  getMonitorChecks(teamId: string, monitorId: string, limit?: number): Promise<CheckResult[]>;
  getMonitorStats(teamId: string, monitorId: string, hours?: number): Promise<MonitorStatsResponse>;
  runCheckNow(teamId: string, monitorId: string): Promise<CheckResult>;
  getHeartbeats(teamId: string): Promise<HeartbeatSummary[]>;
  getHeartbeat(teamId: string, monitorId: string): Promise<HeartbeatDetail>;
  createHeartbeat(teamId: string, payload: CreateHeartbeatRequest): Promise<HeartbeatDetail>;
  updateHeartbeat(
    teamId: string,
    monitorId: string,
    payload: UpdateHeartbeatRequest,
  ): Promise<HeartbeatDetail>;
  rotateHeartbeatToken(teamId: string, monitorId: string): Promise<HeartbeatDetail>;
  deleteHeartbeat(teamId: string, monitorId: string): Promise<void>;
  getHeartbeatEvents(teamId: string, monitorId: string): Promise<HeartbeatEvent[]>;
  getIncidents(teamId: string): Promise<IncidentSummary[]>;
  getIncident(teamId: string, incidentId: string): Promise<IncidentDetail>;
  acknowledgeIncident(teamId: string, incidentId: string): Promise<IncidentDetail>;
}

export function createDemoApiClient(): ApiClient {
  const me = structuredClone(demoMeResponse);
  const teamDetails = structuredClone(demoTeamDetails);
  const teamInvitations = structuredClone(demoTeamInvitations);
  const projectsByTeam = structuredClone(demoProjectsByTeam);
  const monitorsByTeam = structuredClone(demoMonitorDetailsByTeam);
  const checksByMonitor = structuredClone(demoChecksByMonitor);
  const incidentsByTeam = structuredClone(demoIncidentsByTeam);
  const accessTokensByTeam = structuredClone(demoAccessTokensByTeam);
  const alertChannelsByTeam = structuredClone(demoAlertChannelsByTeam);
  const heartbeatsByTeam = structuredClone(demoHeartbeatsByTeam);
  const heartbeatEvents = structuredClone(demoHeartbeatEvents);
  let nextCheckId = 900;
  let nextSeq = 100;

  function findHeartbeat(teamId: string, monitorId: string): HeartbeatDetail {
    const found = (heartbeatsByTeam[teamId] ?? []).find((h) => h.monitorId === monitorId);
    if (!found) throw new ApiError(404, i18n.t('demo.monitorNotFound'));
    return found;
  }

  function assertTeamHasRoom(teamId: string) {
    const used = (monitorsByTeam[teamId] ?? []).length + (heartbeatsByTeam[teamId] ?? []).length;
    if (used >= 20) throw new ApiError(409, i18n.t('demo.teamFull', { max: 20 }));
  }

  return {
    async getMe() {
      return structuredClone(me);
    },
    async updateMe(payload: UpdateMeRequest) {
      if (payload.language !== undefined) me.language = payload.language;
      if (payload.timeZone !== undefined) {
        me.timeZone = payload.timeZone;
        me.timeZoneChosen = true;
      }
      if (payload.quietHoursStart !== undefined) me.quietHoursStart = payload.quietHoursStart;
      if (payload.quietHoursEnd !== undefined) me.quietHoursEnd = payload.quietHoursEnd;
      if (payload.emailAlertsEnabled !== undefined) {
        me.emailAlertsEnabled = payload.emailAlertsEnabled;
      }
      return structuredClone(me);
    },
    async deleteMe() {
      me.teams = [];
      me.invitations = [];
    },
    async getTeamDetail(teamId: string) {
      const team = teamDetails[teamId];
      if (!team) throw new ApiError(404, i18n.t('demo.teamNotFound'));
      return structuredClone(team);
    },
    async createTeam(name: string) {
      const trimmed = name.trim();
      const teamId = `team-demo-${++nextSeq}`;
      const created: TeamDetail = {
        teamId,
        name: trimmed,
        createdAt: new Date().toISOString(),
        members: [
          {
            userId: me.userId,
            displayName: me.displayName,
            email: me.email,
            role: 'admin',
            joinedAt: new Date().toISOString(),
          },
        ],
      };
      teamDetails[teamId] = created;
      teamInvitations[teamId] = [];
      projectsByTeam[teamId] = [];
      monitorsByTeam[teamId] = [];
      incidentsByTeam[teamId] = [];
      me.teams.push({ teamId, name: trimmed, role: 'admin', memberCount: 1 });
      me.teams.sort((a, b) => a.name.localeCompare(b.name));
      return structuredClone(created);
    },
    async renameTeam(teamId: string, name: string) {
      const team = teamDetails[teamId];
      if (!team) throw new ApiError(404, i18n.t('demo.teamNotFound'));
      team.name = name.trim();
      const membership = me.teams.find((t) => t.teamId === teamId);
      if (membership) membership.name = team.name;
      return structuredClone(team);
    },
    async updateMemberRole(teamId: string, userId: string, role: TeamRole) {
      const team = teamDetails[teamId];
      if (!team) throw new ApiError(404, i18n.t('demo.teamNotFound'));
      const target = team.members.find((m) => m.userId === userId);
      if (!target) throw new ApiError(404, i18n.t('demo.memberNotFound'));
      const admins = team.members.filter((m) => m.role === 'admin');
      if (target.role === 'admin' && role === 'member' && admins.length <= 1) {
        throw new ApiError(409, i18n.t('demo.teamNeedsAdmin'));
      }
      target.role = role;
    },
    async removeMember(teamId: string, userId: string) {
      const team = teamDetails[teamId];
      if (!team) throw new ApiError(404, i18n.t('demo.teamNotFound'));
      const target = team.members.find((m) => m.userId === userId);
      if (!target) throw new ApiError(404, i18n.t('demo.memberNotFound'));
      const admins = team.members.filter((m) => m.role === 'admin');
      if (target.role === 'admin' && admins.length <= 1 && team.members.length > 1) {
        throw new ApiError(409, i18n.t('demo.assignAdminBeforeLeaving'));
      }
      team.members = team.members.filter((m) => m.userId !== userId);
      if (userId === me.userId) {
        me.teams = me.teams.filter((t) => t.teamId !== teamId);
      } else {
        const membership = me.teams.find((t) => t.teamId === teamId);
        if (membership) membership.memberCount = team.members.length;
      }
    },
    async getTeamInvitations(teamId: string) {
      return structuredClone(teamInvitations[teamId] ?? []);
    },
    async createTeamInvitation(teamId: string, email: string) {
      const normalized = email.trim().toLowerCase();
      const team = teamDetails[teamId];
      if (team?.members.some((m) => m.email?.toLowerCase() === normalized)) {
        throw new ApiError(409, i18n.t('demo.alreadyMember'));
      }
      const existing = teamInvitations[teamId] ?? [];
      if (existing.some((i) => i.email.toLowerCase() === normalized)) {
        throw new ApiError(409, i18n.t('demo.invitationPending'));
      }
      const created: TeamInvitation = {
        invitationId: `tinv-${++nextSeq}`,
        email: normalized,
        invitedBy: me.displayName,
        createdAt: new Date().toISOString(),
        expiresAt: new Date(Date.now() + 7 * 86_400_000).toISOString(),
      };
      teamInvitations[teamId] = [created, ...existing];
      return structuredClone(created);
    },
    async deleteTeamInvitation(teamId: string, invitationId: string) {
      teamInvitations[teamId] = (teamInvitations[teamId] ?? []).filter(
        (i) => i.invitationId !== invitationId,
      );
    },
    async acceptInvitation(invitationId: string) {
      const inv = me.invitations.find((i) => i.invitationId === invitationId);
      if (!inv) throw new ApiError(404, i18n.t('demo.invitationNotFound'));
      me.invitations = me.invitations.filter((i) => i.invitationId !== invitationId);
      const joined: TeamDetail = {
        teamId: inv.team.teamId,
        name: inv.team.name,
        createdAt: new Date().toISOString(),
        members: [
          {
            userId: me.userId,
            displayName: me.displayName,
            email: me.email,
            role: 'member',
            joinedAt: new Date().toISOString(),
          },
        ],
      };
      teamDetails[joined.teamId] = joined;
      projectsByTeam[joined.teamId] = [];
      monitorsByTeam[joined.teamId] = [];
      incidentsByTeam[joined.teamId] = [];
      me.teams.push({
        teamId: joined.teamId,
        name: joined.name,
        role: 'member',
        memberCount: 1,
      });
      return structuredClone(joined);
    },
    async declineInvitation(invitationId: string) {
      me.invitations = me.invitations.filter((i) => i.invitationId !== invitationId);
    },
    async getAccessTokens(teamId: string) {
      return structuredClone(accessTokensByTeam[teamId] ?? []);
    },
    async createAccessToken(teamId: string, payload: CreateAccessTokenRequest) {
      const now = Date.now();
      const token: AccessToken = {
        tokenId: `at-demo-${++nextSeq}`,
        name: payload.name,
        scope: payload.scope,
        createdAt: new Date(now).toISOString(),
        expiresAt: new Date(now + payload.expiresInDays * 86_400_000).toISOString(),
        lastUsedAt: null,
      };
      accessTokensByTeam[teamId] = [token, ...(accessTokensByTeam[teamId] ?? [])];
      const { lastUsedAt: _, ...created } = token;
      return { ...created, token: `yzy_demo-token-${nextSeq}` };
    },
    async revokeAccessToken(teamId: string, tokenId: string) {
      accessTokensByTeam[teamId] = (accessTokensByTeam[teamId] ?? []).filter((t) => t.tokenId !== tokenId);
    },
    async getAlertChannels(teamId: string) {
      return structuredClone(alertChannelsByTeam[teamId] ?? []);
    },
    async createAlertChannel(teamId: string, payload: CreateAlertChannelRequest) {
      const channel: AlertChannel = {
        channelId: `ac-demo-${++nextSeq}`,
        kind: payload.kind,
        name: payload.name,
        host: new URL(payload.url).host,
        language: payload.language,
        createdAt: new Date().toISOString(),
        lastSentAt: null,
        lastError: null,
        isDisabled: false,
      };
      alertChannelsByTeam[teamId] = [...(alertChannelsByTeam[teamId] ?? []), channel];
      return {
        channel: structuredClone(channel),
        signingSecret: payload.kind === 'webhook' ? `whsec_demo${nextSeq}` : null,
      };
    },
    async testAlertChannel(teamId: string, channelId: string) {
      const channel = (alertChannelsByTeam[teamId] ?? []).find((c) => c.channelId === channelId);
      if (channel) channel.lastSentAt = new Date().toISOString();
      return { delivered: true, error: null };
    },
    async deleteAlertChannel(teamId: string, channelId: string) {
      alertChannelsByTeam[teamId] = (alertChannelsByTeam[teamId] ?? []).filter((c) => c.channelId !== channelId);
    },
    async getProjects(teamId: string) {
      return structuredClone(projectsByTeam[teamId] ?? []);
    },
    async createProject(teamId: string, name: string) {
      const trimmed = name.trim();
      const existing = projectsByTeam[teamId] ?? [];
      if (existing.some((p) => p.name.toLowerCase() === trimmed.toLowerCase())) {
        throw new ApiError(409, i18n.t('demo.projectNameTaken'));
      }
      const created: ProjectSummary = {
        projectId: `p-demo-${++nextSeq}`,
        name: trimmed,
        monitorCount: 0,
        heartbeatCount: 0,
        createdAt: new Date().toISOString(),
      };
      projectsByTeam[teamId] = [...existing, created].sort((a, b) => a.name.localeCompare(b.name));
      return structuredClone(created);
    },
    async deleteProject(teamId: string, projectId: string) {
      projectsByTeam[teamId] = (projectsByTeam[teamId] ?? []).filter(
        (p) => p.projectId !== projectId,
      );
      for (const m of [...(monitorsByTeam[teamId] ?? []), ...(heartbeatsByTeam[teamId] ?? [])]) {
        if (m.projectId === projectId) m.projectId = null;
      }
    },
    async getMonitors(teamId: string) {
      return structuredClone(monitorsByTeam[teamId] ?? []);
    },
    async getMonitor(teamId: string, monitorId: string) {
      const found = (monitorsByTeam[teamId] ?? []).find((m) => m.monitorId === monitorId);
      if (!found) {
        throw new ApiError(404, i18n.t('demo.monitorNotFound'));
      }
      return structuredClone(found);
    },
    async createMonitor(teamId: string, payload: CreateMonitorRequest) {
      const list = monitorsByTeam[teamId] ?? [];
      assertTeamHasRoom(teamId);
      const monitorId = `m-demo-${++nextSeq}`;
      const created: MonitorDetail = {
        monitorId,
        projectId: payload.projectId,
        name: payload.name,
        url: payload.url,
        httpMethod: payload.httpMethod,
        headerNames: payload.headers ? Object.keys(payload.headers) : [],
        hasBody: Boolean(payload.body),
        intervalSeconds: payload.intervalSeconds,
        timeoutMs: payload.timeoutMs,
        status: 'pending',
        isPaused: false,
        lastCheckedAt: null,
        lastTotalMs: null,
        uptime24hPercent: null,
        sslDaysRemaining: null,
        sslIssuer: null,
        sslExpiresAt: null,
        createdAt: new Date().toISOString(),
        assertions: payload.assertions.map((a, idx) => ({
          ...a,
          assertionId: `${monitorId}-a-${idx + 1}`,
        })),
      };
      monitorsByTeam[teamId] = [created, ...list];
      checksByMonitor[monitorId] = [];
      return structuredClone(created);
    },
    async updateMonitor(teamId: string, monitorId: string, payload: UpdateMonitorRequest) {
      const list = monitorsByTeam[teamId] ?? [];
      const monitor = list.find((m) => m.monitorId === monitorId);
      if (!monitor) {
        throw new ApiError(404, i18n.t('demo.monitorNotFound'));
      }
      if (payload.projectId !== undefined) monitor.projectId = payload.projectId;
      if (payload.name !== undefined) monitor.name = payload.name;
      if (payload.url !== undefined) {
        if (isNewServer(monitor.url, payload.url)) {
          monitor.headerNames = [];
          monitor.hasBody = false;
        }
        monitor.url = payload.url;
      }
      if (payload.httpMethod !== undefined) monitor.httpMethod = payload.httpMethod;
      if (payload.headers !== undefined) monitor.headerNames = Object.keys(payload.headers);
      if (payload.body !== undefined) monitor.hasBody = Boolean(payload.body);
      if (payload.intervalSeconds !== undefined) monitor.intervalSeconds = payload.intervalSeconds;
      if (payload.timeoutMs !== undefined) monitor.timeoutMs = payload.timeoutMs;
      if (payload.isPaused !== undefined) {
        monitor.isPaused = payload.isPaused;
        monitor.status = payload.isPaused ? 'paused' : monitor.lastCheckedAt ? 'up' : 'pending';
      }
      if (payload.assertions !== undefined) {
        monitor.assertions = payload.assertions.map((a, idx) => ({
          ...a,
          assertionId: `${monitorId}-a-${idx + 1}`,
        }));
      }
      return structuredClone(monitor);
    },
    async deleteMonitor(teamId: string, monitorId: string) {
      const list = monitorsByTeam[teamId] ?? [];
      const next = list.filter((m) => m.monitorId !== monitorId);
      if (next.length === list.length) {
        throw new ApiError(404, i18n.t('demo.monitorNotFound'));
      }
      monitorsByTeam[teamId] = next;
      delete checksByMonitor[monitorId];
    },
    async getMonitorChecks(_teamId: string, monitorId: string, limit = 50) {
      return structuredClone((checksByMonitor[monitorId] ?? []).slice(0, limit));
    },
    async getMonitorStats(_teamId: string, monitorId: string, hours = 24) {
      return {
        monitorId,
        hours,
        buckets: buildDemoStatsBuckets(monitorId, hours),
      };
    },
    async runCheckNow(teamId: string, monitorId: string) {
      const list = monitorsByTeam[teamId] ?? [];
      const monitor = list.find((m) => m.monitorId === monitorId);
      if (!monitor) {
        throw new ApiError(404, i18n.t('demo.monitorNotFound'));
      }

      const dnsMs = 11;
      const tcpMs = 17;
      const tlsMs = 31;
      const ttfbMs = monitor.status === 'down' ? 1950 : monitor.status === 'degraded' ? 680 : 62;
      const totalMs = dnsMs + tcpMs + tlsMs + ttfbMs + 10;

      const result: CheckResult = {
        checkResultId: ++nextCheckId,
        monitorId,
        executedAt: new Date().toISOString(),
        status: monitor.status === 'paused' || monitor.status === 'pending' ? 'up' : monitor.status,
        httpStatusCode: monitor.status === 'down' ? 502 : 200,
        dnsMs,
        tcpMs,
        tlsMs,
        ttfbMs,
        totalMs,
        sslDaysRemaining: monitor.sslDaysRemaining,
        errorSummary:
          monitor.status === 'down'
            ? 'Unexpected HTTP status 502.'
            : monitor.status === 'degraded'
              ? `Total latency ${totalMs} ms is over the limit.`
              : null,
      };

      monitor.lastCheckedAt = result.executedAt;
      monitor.lastTotalMs = result.totalMs;
      if (monitor.status === 'pending') monitor.status = result.status;
      checksByMonitor[monitorId] = [result, ...(checksByMonitor[monitorId] ?? [])];
      return structuredClone(result);
    },
    async getHeartbeats(teamId: string) {
      return structuredClone(heartbeatsByTeam[teamId] ?? []);
    },
    async getHeartbeat(teamId: string, monitorId: string) {
      return structuredClone(findHeartbeat(teamId, monitorId));
    },
    async createHeartbeat(teamId: string, payload: CreateHeartbeatRequest) {
      assertTeamHasRoom(teamId);
      const created: HeartbeatDetail = {
        ...payload,
        monitorId: `h-demo-${++nextSeq}`,
        status: 'pending',
        isPaused: false,
        lastPingAt: null,
        nextPingDueAt: null,
        createdAt: new Date().toISOString(),
        pingPath: `/hb/demo-token-${nextSeq}`,
      };
      heartbeatsByTeam[teamId] = [...(heartbeatsByTeam[teamId] ?? []), created];
      heartbeatEvents[created.monitorId] = [];
      return structuredClone(created);
    },
    async updateHeartbeat(teamId: string, monitorId: string, payload: UpdateHeartbeatRequest) {
      const heartbeat = findHeartbeat(teamId, monitorId);
      Object.assign(heartbeat, payload);
      if (payload.isPaused !== undefined) {
        heartbeat.status = payload.isPaused
          ? 'paused'
          : (heartbeatEvents[monitorId]?.[0]?.status ?? 'pending');
      }
      heartbeat.nextPingDueAt =
        heartbeat.status === 'up'
          ? new Date(Date.now() + (heartbeat.periodSeconds + heartbeat.graceSeconds) * 1000).toISOString()
          : null;
      return structuredClone(heartbeat);
    },
    async rotateHeartbeatToken(teamId: string, monitorId: string) {
      const heartbeat = findHeartbeat(teamId, monitorId);
      heartbeat.pingPath = `/hb/demo-token-${++nextSeq}`;
      return structuredClone(heartbeat);
    },
    async deleteHeartbeat(teamId: string, monitorId: string) {
      findHeartbeat(teamId, monitorId);
      heartbeatsByTeam[teamId] = heartbeatsByTeam[teamId].filter((h) => h.monitorId !== monitorId);
      incidentsByTeam[teamId] = (incidentsByTeam[teamId] ?? []).filter((i) => i.monitorId !== monitorId);
    },
    async getHeartbeatEvents(_teamId: string, monitorId: string) {
      return structuredClone(heartbeatEvents[monitorId] ?? []);
    },
    async getIncidents(teamId: string) {
      return structuredClone(incidentsByTeam[teamId] ?? []);
    },
    async getIncident(teamId: string, incidentId: string) {
      const found = (incidentsByTeam[teamId] ?? []).find((i) => i.incidentId === incidentId);
      if (!found) {
        throw new ApiError(404, i18n.t('demo.incidentNotFound'));
      }
      return structuredClone(found);
    },
    async acknowledgeIncident(teamId: string, incidentId: string) {
      const found = (incidentsByTeam[teamId] ?? []).find((i) => i.incidentId === incidentId);
      if (!found) {
        throw new ApiError(404, i18n.t('demo.incidentNotFound'));
      }
      if (found.status === 'resolved') {
        throw new ApiError(409, i18n.t('demo.incidentResolved'));
      }
      if (!found.acknowledgedAt) {
        found.acknowledgedAt = new Date().toISOString();
        found.acknowledgedBy = {
          userId: me.userId,
          displayName: me.displayName,
        };
      }
      return structuredClone(found);
    },
  };
}

/**
 * The unsubscribe link of an alert email. No sign-in: the token is the credential.
 * Resolves on 204, rejects with ApiError otherwise. In demo mode nothing is sent.
 */
export async function unsubscribeEmailAlerts(token: string): Promise<void> {
  if (appConfig.isDemoMode) {
    return;
  }

  const response = await fetch(
    `${appConfig.apiBaseUrl}/api/email/unsubscribe?token=${encodeURIComponent(token)}`,
    { method: 'POST', headers: { 'Accept-Language': currentLanguage() } },
  );
  if (response.status !== 204) {
    throw new ApiError(response.status, `HTTP ${response.status}`);
  }
}

export function createHttpApiClient(getAccessToken: () => Promise<string | null>): ApiClient {
  async function request<T>(path: string, init?: RequestInit): Promise<T> {
    const token = await getAccessToken();
    const headers = new Headers(init?.headers);
    headers.set('Accept', 'application/json');
    // User-facing 409/429 details come back in this language.
    headers.set('Accept-Language', currentLanguage());
    if (init?.body && !headers.has('Content-Type')) {
      headers.set('Content-Type', 'application/json');
    }
    if (token) {
      headers.set('Authorization', `Bearer ${token}`);
    }

    const response = await fetch(`${appConfig.apiBaseUrl}${path}`, {
      ...init,
      headers,
    });

    if (!response.ok) {
      let problem: ProblemDetails | undefined;
      try {
        problem = (await response.json()) as ProblemDetails;
      } catch {
        // Ignore non-JSON error bodies.
      }
      throw new ApiError(
        response.status,
        problem?.detail || problem?.title || `HTTP ${response.status}`,
        problem,
      );
    }

    if (response.status === 204) {
      return undefined as T;
    }

    return (await response.json()) as T;
  }

  return {
    getMe: () => request<MeResponse>('/api/me'),
    updateMe: (payload: UpdateMeRequest) =>
      request<MeResponse>('/api/me', { method: 'PATCH', body: JSON.stringify(payload) }),
    deleteMe: () => request<void>('/api/me', { method: 'DELETE' }),
    getTeamDetail: (teamId: string) => request<TeamDetail>(`/api/teams/${teamId}`),
    createTeam: (name: string) =>
      request<TeamDetail>('/api/teams', { method: 'POST', body: JSON.stringify({ name }) }),
    renameTeam: (teamId: string, name: string) =>
      request<TeamDetail>(`/api/teams/${teamId}`, {
        method: 'PATCH',
        body: JSON.stringify({ name }),
      }),
    updateMemberRole: (teamId: string, userId: string, role: TeamRole) =>
      request<void>(`/api/teams/${teamId}/members/${userId}`, {
        method: 'PATCH',
        body: JSON.stringify({ role }),
      }),
    removeMember: (teamId: string, userId: string) =>
      request<void>(`/api/teams/${teamId}/members/${userId}`, { method: 'DELETE' }),
    getTeamInvitations: async (teamId: string) =>
      (
        await request<{ invitations: TeamInvitation[] }>(`/api/teams/${teamId}/invitations`)
      ).invitations,
    createTeamInvitation: (teamId: string, email: string) =>
      request<TeamInvitation>(`/api/teams/${teamId}/invitations`, {
        method: 'POST',
        body: JSON.stringify({ email }),
      }),
    deleteTeamInvitation: (teamId: string, invitationId: string) =>
      request<void>(`/api/teams/${teamId}/invitations/${invitationId}`, { method: 'DELETE' }),
    acceptInvitation: (invitationId: string) =>
      request<TeamDetail>(`/api/invitations/${invitationId}/accept`, { method: 'POST' }),
    declineInvitation: (invitationId: string) =>
      request<void>(`/api/invitations/${invitationId}/decline`, { method: 'POST' }),
    getAccessTokens: async (teamId: string) =>
      (await request<{ tokens: AccessToken[] }>(`/api/teams/${teamId}/access-tokens`)).tokens,
    createAccessToken: (teamId: string, payload: CreateAccessTokenRequest) =>
      request<CreatedAccessToken>(`/api/teams/${teamId}/access-tokens`, {
        method: 'POST',
        body: JSON.stringify(payload),
      }),
    revokeAccessToken: (teamId: string, tokenId: string) =>
      request<void>(`/api/teams/${teamId}/access-tokens/${tokenId}`, { method: 'DELETE' }),
    getAlertChannels: async (teamId: string) =>
      (await request<{ channels: AlertChannel[] }>(`/api/teams/${teamId}/alert-channels`)).channels,
    createAlertChannel: (teamId: string, payload: CreateAlertChannelRequest) =>
      request<CreatedAlertChannel>(`/api/teams/${teamId}/alert-channels`, {
        method: 'POST',
        body: JSON.stringify(payload),
      }),
    testAlertChannel: (teamId: string, channelId: string) =>
      request<AlertChannelTest>(`/api/teams/${teamId}/alert-channels/${channelId}/test`, { method: 'POST' }),
    deleteAlertChannel: (teamId: string, channelId: string) =>
      request<void>(`/api/teams/${teamId}/alert-channels/${channelId}`, { method: 'DELETE' }),
    getProjects: async (teamId: string) =>
      (await request<{ projects: ProjectSummary[] }>(`/api/teams/${teamId}/projects`)).projects,
    createProject: (teamId: string, name: string) =>
      request<ProjectSummary>(`/api/teams/${teamId}/projects`, {
        method: 'POST',
        body: JSON.stringify({ name }),
      }),
    deleteProject: (teamId: string, projectId: string) =>
      request<void>(`/api/teams/${teamId}/projects/${projectId}`, { method: 'DELETE' }),
    getMonitors: async (teamId: string) =>
      (await request<{ monitors: MonitorSummary[] }>(`/api/teams/${teamId}/monitors`)).monitors,
    getMonitor: (teamId: string, monitorId: string) =>
      request<MonitorDetail>(`/api/teams/${teamId}/monitors/${monitorId}`),
    createMonitor: (teamId: string, payload: CreateMonitorRequest) =>
      request<MonitorDetail>(`/api/teams/${teamId}/monitors`, {
        method: 'POST',
        body: JSON.stringify(payload),
      }),
    updateMonitor: (teamId: string, monitorId: string, payload: UpdateMonitorRequest) =>
      request<MonitorDetail>(`/api/teams/${teamId}/monitors/${monitorId}`, {
        method: 'PATCH',
        body: JSON.stringify(payload),
      }),
    deleteMonitor: (teamId: string, monitorId: string) =>
      request<void>(`/api/teams/${teamId}/monitors/${monitorId}`, { method: 'DELETE' }),
    getMonitorChecks: async (teamId: string, monitorId: string, limit = 50) =>
      (
        await request<{ checks: CheckResult[] }>(
          `/api/teams/${teamId}/monitors/${monitorId}/checks?limit=${limit}`,
        )
      ).checks,
    getMonitorStats: (teamId: string, monitorId: string, hours = 24) =>
      request<MonitorStatsResponse>(
        `/api/teams/${teamId}/monitors/${monitorId}/stats?hours=${hours}`,
      ),
    runCheckNow: (teamId: string, monitorId: string) =>
      request<CheckResult>(`/api/teams/${teamId}/monitors/${monitorId}/check-now`, {
        method: 'POST',
      }),
    getHeartbeats: async (teamId: string) =>
      (await request<{ heartbeats: HeartbeatSummary[] }>(`/api/teams/${teamId}/heartbeats`))
        .heartbeats,
    getHeartbeat: (teamId: string, monitorId: string) =>
      request<HeartbeatDetail>(`/api/teams/${teamId}/heartbeats/${monitorId}`),
    createHeartbeat: (teamId: string, payload: CreateHeartbeatRequest) =>
      request<HeartbeatDetail>(`/api/teams/${teamId}/heartbeats`, {
        method: 'POST',
        body: JSON.stringify(payload),
      }),
    updateHeartbeat: (teamId: string, monitorId: string, payload: UpdateHeartbeatRequest) =>
      request<HeartbeatDetail>(`/api/teams/${teamId}/heartbeats/${monitorId}`, {
        method: 'PATCH',
        body: JSON.stringify(payload),
      }),
    rotateHeartbeatToken: (teamId: string, monitorId: string) =>
      request<HeartbeatDetail>(`/api/teams/${teamId}/heartbeats/${monitorId}/rotate-token`, {
        method: 'POST',
      }),
    deleteHeartbeat: (teamId: string, monitorId: string) =>
      request<void>(`/api/teams/${teamId}/heartbeats/${monitorId}`, { method: 'DELETE' }),
    getHeartbeatEvents: async (teamId: string, monitorId: string) =>
      (
        await request<{ events: HeartbeatEvent[] }>(
          `/api/teams/${teamId}/heartbeats/${monitorId}/events`,
        )
      ).events,
    getIncidents: async (teamId: string) =>
      (await request<{ incidents: IncidentSummary[] }>(`/api/teams/${teamId}/incidents`))
        .incidents,
    getIncident: (teamId: string, incidentId: string) =>
      request<IncidentDetail>(`/api/teams/${teamId}/incidents/${incidentId}`),
    acknowledgeIncident: (teamId: string, incidentId: string) =>
      request<IncidentDetail>(`/api/teams/${teamId}/incidents/${incidentId}/acknowledge`, {
        method: 'POST',
      }),
  };
}
