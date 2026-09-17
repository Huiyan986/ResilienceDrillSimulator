import type {
  Cluster,
  ClusterSpec,
  ClusterSummary,
  DrillInsight,
  DrillReport,
  FailureRequest,
  HealthStatus,
  ReadinessResult,
  RealClusterImportResponse,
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
    includeResilienceAnalysis = false,
    includeAiAnalysis = false
  ): Promise<DrillReport> {
    const params = new URLSearchParams();
    if (includeResilienceAnalysis) params.set('includeResilienceAnalysis', 'true');
    if (includeAiAnalysis) params.set('includeAiAnalysis', 'true');
    const query = params.toString() ? `?${params}` : '';
    return request<DrillReport>(`${BASE}/simulation/run${query}`, {
      method: 'POST',
      // failureType is a numeric enum — sent as a number to match backend.
      body: JSON.stringify(req),
    });
  },

  /** Read the insight previously computed for a report (404 when not analyzed). */
  getAnalysis(reportId: string): Promise<DrillInsight> {
    return request<DrillInsight>(
      `${BASE}/reports/${encodeURIComponent(reportId)}/analysis`
    );
  },

  /** Compute (or recompute) the insight for a report. */
  createAnalysis(reportId: string): Promise<DrillInsight> {
    return request<DrillInsight>(
      `${BASE}/reports/${encodeURIComponent(reportId)}/analysis`,
      { method: 'POST' }
    );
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

  /** Parse a ClusterManifest.xml into a topology preview (not persisted). */
  importManifestPreview(
    manifestXml: string,
    name?: string
  ): Promise<Cluster> {
    return request<Cluster>(`${BASE}/cluster/import/preview`, {
      method: 'POST',
      body: JSON.stringify({ manifestXml, name }),
    });
  },

  /** Parse a ClusterManifest.xml and save it as a named topology. */
  importManifest(manifestXml: string, name?: string): Promise<Cluster> {
    return request<Cluster>(`${BASE}/cluster/import`, {
      method: 'POST',
      body: JSON.stringify({ manifestXml, name }),
    });
  },

  /** Recursively import all ClusterManifest.xml under a local folder path. */
  importManifestFolder(
    path: string
  ): Promise<{ imported: string[]; errors: string[] }> {
    return request<{ imported: string[]; errors: string[] }>(
      `${BASE}/cluster/import/folder`,
      {
        method: 'POST',
        body: JSON.stringify({ path }),
      }
    );
  },

  // --- Real cluster import ---

  /** List real clusters available for import, optionally filtered. */
  listRealClusters(opts?: {
    fleet?: string;
    search?: string;
    refresh?: boolean;
  }): Promise<ClusterSummary[]> {
    const params = new URLSearchParams();
    if (opts?.fleet) params.set('fleet', opts.fleet);
    if (opts?.search) params.set('search', opts.search);
    if (opts?.refresh) params.set('refresh', 'true');
    const query = params.toString() ? `?${params}` : '';
    return request<ClusterSummary[]>(`${BASE}/realclusters${query}`);
  },

  /**
   * Import a real cluster's live topology snapshot. Set `preview` to inspect the
   * result without persisting, or `activate` to make it the active topology.
   */
  importRealCluster(opts: {
    clusterName: string;
    name?: string;
    preview?: boolean;
    activate?: boolean;
  }): Promise<RealClusterImportResponse> {
    return request<RealClusterImportResponse>(`${BASE}/realclusters/import`, {
      method: 'POST',
      body: JSON.stringify(opts),
    });
  },
};
