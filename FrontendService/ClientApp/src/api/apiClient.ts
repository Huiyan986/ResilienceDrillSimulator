import type {
  Cluster,
  ClusterSpec,
  DrillReport,
  FailureRequest,
  HealthStatus,
  ReadinessResult,
  UpgradeStatus,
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

  // --- Custom topology (Cluster Builder) ---

  /** Validate + build a ClusterSpec and return the topology WITHOUT persisting. */
  buildCluster(spec: ClusterSpec): Promise<Cluster> {
    return request<Cluster>(`${BASE}/cluster/build`, {
      method: 'POST',
      body: JSON.stringify(spec),
    });
  },

  /** List names of all saved named topologies. */
  listTopologies(): Promise<string[]> {
    return request<string[]>(`${BASE}/cluster/topologies`);
  },

  /** Get a saved named topology. */
  getTopology(name: string): Promise<Cluster> {
    return request<Cluster>(
      `${BASE}/cluster/topologies/${encodeURIComponent(name)}`
    );
  },

  /** Validate + build + save a ClusterSpec as a named topology. */
  saveTopology(spec: ClusterSpec): Promise<Cluster> {
    return request<Cluster>(`${BASE}/cluster/topologies`, {
      method: 'POST',
      body: JSON.stringify(spec),
    });
  },

  /** Delete a named topology. */
  deleteTopology(name: string): Promise<void> {
    return request<void>(
      `${BASE}/cluster/topologies/${encodeURIComponent(name)}`,
      { method: 'DELETE' }
    );
  },

  /** Make the named topology the active one used by simulations. */
  setActiveTopology(name: string): Promise<void> {
    return request<void>(
      `${BASE}/cluster/active/${encodeURIComponent(name)}`,
      { method: 'PUT' }
    );
  },

  /** Read-only SF upgrade progress (Available=false when not in a cluster). */
  getUpgradeStatus(): Promise<UpgradeStatus> {
    return request<UpgradeStatus>(`${BASE}/cluster/upgrade-status`);
  },
};
