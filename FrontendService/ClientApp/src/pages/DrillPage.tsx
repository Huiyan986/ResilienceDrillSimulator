import { useEffect, useMemo, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { apiClient } from '../api/apiClient';
import { FailureType } from '../api/types';
import type { Cluster, FailureRequest } from '../api/types';
import ClusterView from '../components/ClusterView';
import UpgradeStatusPanel from '../components/UpgradeStatusPanel';
import styles from './DrillPage.module.css';

const FAILURE_OPTIONS: { value: FailureType; label: string }[] = [
  { value: FailureType.AZ, label: 'Availability Zone' },
  { value: FailureType.Colo, label: 'Colo' },
  { value: FailureType.Row, label: 'Row' },
  { value: FailureType.Nodes, label: 'Specific Nodes' },
];

/** Distinct values for the chosen scope field, derived from the cluster. */
function scopeValues(cluster: Cluster | null, failureType: FailureType): string[] {
  if (!cluster) return [];
  const pick = (fn: (n: Cluster['nodes'][number]) => string) =>
    [...new Set(cluster.nodes.map(fn))].sort();
  switch (failureType) {
    case FailureType.AZ:
      return pick((n) => n.az);
    case FailureType.Colo:
      return pick((n) => n.colo);
    case FailureType.Row:
      return pick((n) => n.row);
    default:
      return [];
  }
}

export default function DrillPage() {
  const navigate = useNavigate();
  const [cluster, setCluster] = useState<Cluster | null>(null);
  const [loadError, setLoadError] = useState<string | null>(null);

  const [failureType, setFailureType] = useState<FailureType>(FailureType.AZ);
  const [failure, setFailure] = useState<string>('');
  const [nodeNames, setNodeNames] = useState<string[]>([]);
  const [includeResilience, setIncludeResilience] = useState(false);
  const [includeAiAnalysis, setIncludeAiAnalysis] = useState(true);

  const [submitting, setSubmitting] = useState(false);
  const [formError, setFormError] = useState<string | null>(null);

  useEffect(() => {
    apiClient
      .getCluster()
      .then(setCluster)
      .catch((e) => setLoadError(String(e)));
  }, []);

  const values = useMemo(
    () => scopeValues(cluster, failureType),
    [cluster, failureType]
  );

  const isNodes = failureType === FailureType.Nodes;

  // Reset node selection when the failure type changes.
  useEffect(() => {
    setNodeNames([]);
    setFormError(null);
  }, [failureType]);

  // Keep the selected target in sync with the available values. The cluster loads
  // asynchronously, so on first render `values` is empty and `failure` stays ''
  // even though the <select> visually shows the first option. Default to the first
  // value whenever the current selection is not among the available ones.
  useEffect(() => {
    if (!isNodes && values.length > 0 && !values.includes(failure)) {
      setFailure(values[0]);
    }
  }, [values, isNodes, failure]);

  function toggleNode(name: string) {
    setNodeNames((prev) =>
      prev.includes(name) ? prev.filter((n) => n !== name) : [...prev, name]
    );
  }

  async function onSubmit(e: React.FormEvent) {
    e.preventDefault();
    setFormError(null);

    // Client-side validation mirroring SimulationController.
    if (isNodes && nodeNames.length === 0) {
      setFormError('Select at least one node for a Nodes failure.');
      return;
    }
    if (!isNodes && !failure) {
      setFormError('Choose a target value for AZ/Colo/Row failure.');
      return;
    }

    const request: FailureRequest = isNodes
      ? { failureType, nodeNames }
      : { failureType, failure };

    setSubmitting(true);
    try {
      const report = await apiClient.runSimulation(request, includeResilience, includeAiAnalysis);
      navigate(`/result/${encodeURIComponent(report.id)}`, {
        state: { report },
      });
    } catch (err) {
      setFormError(String(err));
    } finally {
      setSubmitting(false);
    }
  }

  return (
    <div className={styles.page}>
      <div className={styles.form}>
        <h2>Run a Resilience Drill</h2>
        <p className={styles.configLink}>
          Simulating the active topology. <Link to="/config">Configure cluster →</Link>
        </p>

        <form onSubmit={onSubmit}>
          <label className={styles.field}>
            <span>Failure type</span>
            <select
              value={failureType}
              onChange={(e) => setFailureType(Number(e.target.value))}
            >
              {FAILURE_OPTIONS.map((o) => (
                <option key={o.value} value={o.value}>
                  {o.label}
                </option>
              ))}
            </select>
          </label>

          {!isNodes && (
            <label className={styles.field}>
              <span>Target</span>
              <select
                value={failure}
                onChange={(e) => setFailure(e.target.value)}
              >
                {values.map((v) => (
                  <option key={v} value={v}>
                    {v}
                  </option>
                ))}
              </select>
            </label>
          )}

          {isNodes && (
            <div className={styles.field}>
              <span>Nodes to fail</span>
              <div className={styles.nodePicker}>
                {cluster?.nodes.map((n) => (
                  <label key={n.name} className={styles.nodeCheck}>
                    <input
                      type="checkbox"
                      checked={nodeNames.includes(n.name)}
                      onChange={() => toggleNode(n.name)}
                    />
                    {n.name}
                  </label>
                ))}
              </div>
            </div>
          )}

          <label className={styles.toggle}>
            <input
              type="checkbox"
              checked={includeResilience}
              onChange={(e) => setIncludeResilience(e.target.checked)}
            />
            Include resilience scope analysis (slower)
          </label>

          <label className={styles.toggle}>
            <input
              type="checkbox"
              checked={includeAiAnalysis}
              onChange={(e) => setIncludeAiAnalysis(e.target.checked)}
            />
            Include AI analysis (blast radius, partition risk, recovery plan)
          </label>

          {formError && <p className={styles.error}>{formError}</p>}

          <button type="submit" className={styles.runBtn} disabled={submitting}>
            {submitting ? 'Running…' : 'Fail & Run Drill'}
          </button>
        </form>
      </div>

      <div className={styles.viewer}>
        {loadError && <p className={styles.error}>Failed to load cluster: {loadError}</p>}
        {cluster ? (
          <ClusterView cluster={cluster} />
        ) : (
          !loadError && <p>Loading cluster…</p>
        )}
        <UpgradeStatusPanel />
      </div>
    </div>
  );
}
