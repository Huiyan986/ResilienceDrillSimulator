import { useEffect, useState } from 'react';
import { Link, useLocation, useParams } from 'react-router-dom';
import { apiClient } from '../api/apiClient';
import InsightPanel from '../components/InsightPanel';
import type { DrillReport, ResilienceScope, ScopeInstanceResult } from '../api/types';
import styles from './ResultPage.module.css';

function ReadinessBadge({ percent }: { percent: number }) {
  const tone =
    percent >= 100 ? styles.ok : percent >= 50 ? styles.warn : styles.bad;
  return <span className={`${styles.badge} ${tone}`}>{percent.toFixed(1)}%</span>;
}

function ScopeGroup({
  label,
  overallOk,
  results,
}: {
  label: string;
  overallOk: boolean;
  results: ScopeInstanceResult[];
}) {
  if (!results || results.length === 0) {
    return (
      <div className={styles.resItem}>
        <span>{label}</span>
        <span className={overallOk ? styles.ok : styles.bad}>
          {overallOk ? 'Resilient' : 'Not resilient'}
        </span>
      </div>
    );
  }

  // Show weakest (lowest readiness) instances first.
  const sorted = [...results].sort((a, b) => a.readinessPercent - b.readinessPercent);

  return (
    <div className={styles.scopeGroup}>
      <div className={styles.scopeGroupHead}>
        <span>{label}</span>
        <span className={overallOk ? styles.ok : styles.bad}>
          {overallOk ? 'Resilient' : 'Not resilient'}
        </span>
      </div>
      <table className={styles.scopeTable}>
        <thead>
          <tr>
            <th>Fail</th>
            <th>Readiness after</th>
            <th>Impacted</th>
          </tr>
        </thead>
        <tbody>
          {sorted.map((r) => {
            const tone =
              r.readinessPercent >= 100
                ? styles.ok
                : r.readinessPercent >= 50
                ? styles.warn
                : styles.bad;
            return (
              <tr key={r.instance}>
                <td className={styles.scopeInstance}>{r.instance}</td>
                <td>
                  <div className={styles.miniTrack}>
                    <div
                      className={`${styles.miniFill} ${tone}`}
                      style={{ width: `${Math.max(0, Math.min(100, r.readinessPercent))}%` }}
                    />
                  </div>
                  <span className={tone}>{r.readinessPercent.toFixed(1)}%</span>
                </td>
                <td>
                  {r.impactedPartitions}/{r.totalPartitions}
                </td>
              </tr>
            );
          })}
        </tbody>
      </table>
    </div>
  );
}

function ResilienceSection({ scope }: { scope: ResilienceScope }) {
  return (
    <section className={styles.card}>
      <h3>Resilience Scope</h3>
      <p className={styles.scopeHint}>
        Remaining cluster readiness after losing each single AZ / Colo / Row
        (weakest first).
      </p>
      <ScopeGroup label="Any single AZ" overallOk={scope.azResilient} results={scope.azResults} />
      <ScopeGroup label="Any single Colo" overallOk={scope.coloResilient} results={scope.coloResults} />
      <ScopeGroup label="Any single Row" overallOk={scope.rowResilient} results={scope.rowResults} />
    </section>
  );
}

export default function ResultPage() {
  const { id } = useParams<{ id: string }>();
  const location = useLocation();
  const stateReport = (location.state as { report?: DrillReport } | null)?.report;

  const [report, setReport] = useState<DrillReport | null>(stateReport ?? null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (report || !id) return;
    apiClient
      .getReport(id)
      .then(setReport)
      .catch((e) => setError(String(e)));
  }, [id, report]);

  if (error) {
    return (
      <div className={styles.page}>
        <p className={styles.errorText}>Failed to load report: {error}</p>
        <Link to="/">← Back to drills</Link>
      </div>
    );
  }

  if (!report) {
    return (
      <div className={styles.page}>
        <p>Loading report…</p>
      </div>
    );
  }

  const after = report.afterReadiness;
  const affected = report.affectedResources;

  return (
    <div className={styles.page}>
      <div className={styles.topBar}>
        <h2>Drill Result</h2>
        <Link to="/" className={styles.backLink}>
          ← Run another
        </Link>
      </div>
      <p className={styles.reportId}>Report {report.id}</p>

      <div className={styles.comparison}>
        <div className={styles.card}>
          <h3>Before</h3>
          <ReadinessBadge percent={report.beforeReadinessPercent} />
        </div>
        <div className={styles.arrow}>→</div>
        <div className={styles.card}>
          <h3>After</h3>
          <ReadinessBadge percent={report.afterReadinessPercent} />
        </div>
      </div>

      <section className={styles.card}>
        <h3>Partition Health (after)</h3>
        <div className={styles.counts}>
          <div className={styles.count}>
            <span className={styles.countNum}>{after.healthyPartitions}</span>
            <span>Healthy</span>
          </div>
          <div className={styles.count}>
            <span className={styles.countNum}>{after.noPrimaryPartitions}</span>
            <span>No primary</span>
          </div>
          <div className={styles.count}>
            <span className={styles.countNum}>{after.quorumLostPartitions}</span>
            <span>Quorum lost</span>
          </div>
          <div className={styles.count}>
            <span className={styles.countNum}>{after.totalPartitions}</span>
            <span>Total</span>
          </div>
          <div className={styles.count}>
            <span className={styles.countNum}>{report.impactedPartitions}</span>
            <span>Impacted</span>
          </div>
        </div>
      </section>

      <section className={styles.card}>
        <h3>Affected Resources</h3>
        <p className={styles.affLabel}>
          Nodes ({affected.affectedNodes.length})
        </p>
        <div className={styles.chips}>
          {affected.affectedNodes.length ? (
            affected.affectedNodes.map((n) => (
              <span key={n} className={styles.chip}>
                {n}
              </span>
            ))
          ) : (
            <span className={styles.muted}>None</span>
          )}
        </div>
        <p className={styles.affLabel}>
          Replicas ({affected.affectedReplicas.length})
        </p>
        <div className={styles.chips}>
          {affected.affectedReplicas.length ? (
            affected.affectedReplicas.map((r) => (
              <span key={r} className={styles.chip}>
                {r}
              </span>
            ))
          ) : (
            <span className={styles.muted}>None</span>
          )}
        </div>
      </section>

      {report.resilienceAnalysis && (
        <ResilienceSection scope={report.resilienceAnalysis} />
      )}

      <InsightPanel reportId={report.id} initialInsight={report.insight} />
    </div>
  );
}
