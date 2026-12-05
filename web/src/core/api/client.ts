import { appConfig } from '../config';
import {
  buildDemoStatsBuckets,
  demoChecksByMonitor,
  demoIncidentsByTeam,
  demoMeResponse,
  demoMonitorDetailsByTeam,
  demoProjectsByTeam,
} from './demoData';
import type {
  CheckResult,
  CreateMonitorRequest,
  IncidentDetail,
  IncidentSummary,
  MeResponse,
  MonitorDetail,
  MonitorStatsResponse,
  MonitorSummary,
  ProblemDetails,
  ProjectSummary,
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
  getProjects(teamId: string): Promise<ProjectSummary[]>;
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
  getIncidents(teamId: string): Promise<IncidentSummary[]>;
  getIncident(teamId: string, incidentId: string): Promise<IncidentDetail>;
  acknowledgeIncident(teamId: string, incidentId: string): Promise<IncidentDetail>;
}

export function createDemoApiClient(): ApiClient {
  const monitorsByTeam = structuredClone(demoMonitorDetailsByTeam);
  const checksByMonitor = structuredClone(demoChecksByMonitor);
  const incidentsByTeam = structuredClone(demoIncidentsByTeam);
  let nextCheckId = 900;
  let nextMonitorSeq = 10;

  return {
    async getMe() {
      return structuredClone(demoMeResponse);
    },
    async getProjects(teamId: string) {
      return structuredClone(demoProjectsByTeam[teamId] ?? []);
    },
    async getMonitors(teamId: string) {
      return structuredClone(monitorsByTeam[teamId] ?? []);
    },
    async getMonitor(teamId: string, monitorId: string) {
      const found = (monitorsByTeam[teamId] ?? []).find((m) => m.monitorId === monitorId);
      if (!found) {
        throw new ApiError(404, 'Monitor no encontrado.');
      }
      return structuredClone(found);
    },
    async createMonitor(teamId: string, payload: CreateMonitorRequest) {
      const list = monitorsByTeam[teamId] ?? [];
      if (list.length >= 20) {
        throw new ApiError(409, 'El equipo ha alcanzado el límite de 20 monitores.');
      }
      const monitorId = `m-demo-${++nextMonitorSeq}`;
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
        status: 'up',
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
        throw new ApiError(404, 'Monitor no encontrado.');
      }
      if (payload.projectId !== undefined) monitor.projectId = payload.projectId;
      if (payload.name !== undefined) monitor.name = payload.name;
      if (payload.url !== undefined) monitor.url = payload.url;
      if (payload.httpMethod !== undefined) monitor.httpMethod = payload.httpMethod;
      if (payload.headers !== undefined) monitor.headerNames = Object.keys(payload.headers);
      if (payload.body !== undefined) monitor.hasBody = Boolean(payload.body);
      if (payload.intervalSeconds !== undefined) monitor.intervalSeconds = payload.intervalSeconds;
      if (payload.timeoutMs !== undefined) monitor.timeoutMs = payload.timeoutMs;
      if (payload.isPaused !== undefined) {
        monitor.isPaused = payload.isPaused;
        monitor.status = payload.isPaused ? 'paused' : 'up';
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
        throw new ApiError(404, 'Monitor no encontrado.');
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
        throw new ApiError(404, 'Monitor no encontrado.');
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
        status: monitor.status === 'paused' ? 'up' : monitor.status,
        httpStatusCode: monitor.status === 'down' ? 502 : 200,
        dnsMs,
        tcpMs,
        tlsMs,
        ttfbMs,
        totalMs,
        sslDaysRemaining: monitor.sslDaysRemaining,
        errorSummary:
          monitor.status === 'down'
            ? 'HTTP status fue 502, se esperaba 200.'
            : monitor.status === 'degraded'
              ? `Latencia total ${totalMs} ms superó el umbral.`
              : null,
      };

      monitor.lastCheckedAt = result.executedAt;
      monitor.lastTotalMs = result.totalMs;
      checksByMonitor[monitorId] = [result, ...(checksByMonitor[monitorId] ?? [])];
      return structuredClone(result);
    },
    async getIncidents(teamId: string) {
      return structuredClone(incidentsByTeam[teamId] ?? []);
    },
    async getIncident(teamId: string, incidentId: string) {
      const found = (incidentsByTeam[teamId] ?? []).find((i) => i.incidentId === incidentId);
      if (!found) {
        throw new ApiError(404, 'Incidente no encontrado.');
      }
      return structuredClone(found);
    },
    async acknowledgeIncident(teamId: string, incidentId: string) {
      const found = (incidentsByTeam[teamId] ?? []).find((i) => i.incidentId === incidentId);
      if (!found) {
        throw new ApiError(404, 'Incidente no encontrado.');
      }
      if (found.status === 'resolved') {
        throw new ApiError(409, 'El incidente ya está resuelto.');
      }
      if (!found.acknowledgedAt) {
        found.acknowledgedAt = new Date().toISOString();
        found.acknowledgedBy = {
          userId: demoMeResponse.userId,
          displayName: demoMeResponse.displayName,
        };
      }
      return structuredClone(found);
    },
  };
}

export function createHttpApiClient(getAccessToken: () => Promise<string | null>): ApiClient {
  async function request<T>(path: string, init?: RequestInit): Promise<T> {
    const token = await getAccessToken();
    const headers = new Headers(init?.headers);
    headers.set('Accept', 'application/json');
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
    getProjects: async (teamId: string) =>
      (await request<{ projects: ProjectSummary[] }>(`/api/teams/${teamId}/projects`)).projects,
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
      request<void>(`/api/teams/${teamId}/monitors/${monitorId}`, {
        method: 'DELETE',
      }),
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
