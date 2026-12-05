import { appConfig } from '../config';
import { demoIncidentsByTeam, demoMeResponse, demoMonitorsByTeam } from './demoData';
import type { IncidentSummary, MeResponse, MonitorSummary, ProblemDetails } from './types';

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
  getMonitors(teamId: string): Promise<MonitorSummary[]>;
  getIncidents(teamId: string): Promise<IncidentSummary[]>;
}

export function createDemoApiClient(): ApiClient {
  return {
    async getMe() {
      return structuredClone(demoMeResponse);
    },
    async getMonitors(teamId: string) {
      return structuredClone(demoMonitorsByTeam[teamId] ?? []);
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
    getMonitors: (teamId: string) => request<MonitorSummary[]>(`/api/teams/${teamId}/monitors`),
    getIncidents: (teamId: string) => request<IncidentSummary[]>(`/api/teams/${teamId}/incidents`),
  };
}
