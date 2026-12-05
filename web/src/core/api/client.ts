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
  IncidentSummary,
  MeResponse,
  MonitorDetail,
  MonitorStatsResponse,
  MonitorSummary,
  ProblemDetails,
  ProjectSummary,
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
  getMonitorChecks(teamId: string, monitorId: string, limit?: number): Promise<CheckResult[]>;
  getMonitorStats(teamId: string, monitorId: string, hours?: number): Promise<MonitorStatsResponse>;
  runCheckNow(teamId: string, monitorId: string): Promise<CheckResult>;
  getIncidents(teamId: string): Promise<IncidentSummary[]>;
}

export function createDemoApiClient(): ApiClient {
  const monitorsByTeam = structuredClone(demoMonitorDetailsByTeam);
  const checksByMonitor = structuredClone(demoChecksByMonitor);
  let nextCheckId = 900;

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
      return structuredClone(demoIncidentsByTeam[teamId] ?? []);
    },
  };
}

export function createHttpApiClient(getAccessToken: () => Promise<string | null>): ApiClient {
  async function request<T>(path: string, init?: RequestInit): Promise<T> {
    const token = await getAccessToken();
    const headers = new Headers(init?.headers);
    headers.set('Accept', 'application/json');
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
  };
}
