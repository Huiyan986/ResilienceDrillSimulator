import type {
  Cluster,
  DrillReport,
  FailureRequest,
  HealthStatus,
  ReadinessResult,
} from './types';

/** Thrown for any non-2xx response. `status` carries the HTTP status code. */
export class ApiError extends Error {
  status: number;
  constructor(status: number, message: string) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
  }
}

async function request<T>(input: string, init?: RequestInit): Promise<T> {
  const resp = await fetch(input, {
    headers: { 'Content-Type': 'application/json' },
    ...init,
  });

  if (!resp.ok) {
    let detail = resp.statusText;
    try {
      const body = await resp.text();
      if (body) detail = body;
    } catch {
      /* ignore body read failures */
    }
    throw new ApiError(resp.status, `${resp.status} ${detail}`);
  }

  // 204 / empty body guard.
  const text = await resp.text();
  return (text ? JSON.parse(text) : undefined) as T;
}

const BASE = '/api/v1';

export const apiClient = {
  getHealth(): Promise<HealthStatus> {
    return request<HealthStatus>(`${BASE}/health`);
  },

  getCluster(): Promise<Cluster> {
    return request<Cluster>(`${BASE}/cluster`);
  },

  runSimulation(
    req: FailureRequest,
    includeResilienceAnalysis = false
  ): Promise<DrillReport> {
    const query = includeResilienceAnalysis
      ? '?includeResilienceAnalysis=true'
      : '';
    return request<DrillReport>(`${BASE}/simulation/run${query}`, {
      method: 'POST',
      // failureType is a numeric enum — sent as a number to match backend.
      body: JSON.stringify(req),
    });
  },

  getSimulationResult(id: string): Promise<ReadinessResult> {
    return request<ReadinessResult>(
      `${BASE}/simulation/results/${encodeURIComponent(id)}`
    );
  },

  getReport(reportId: string): Promise<DrillReport> {
    return request<DrillReport>(
      `${BASE}/reports/${encodeURIComponent(reportId)}`
    );
  },
};
