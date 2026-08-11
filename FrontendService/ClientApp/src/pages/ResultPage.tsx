import { useEffect, useState } from 'react';
import { Link, useLocation, useParams } from 'react-router-dom';
import { apiClient } from '../api/apiClient';
import type { DrillReport, ResilienceScope } from '../api/types';
import styles from './ResultPage.module.css';

function ReadinessBadge({ percent }: { percent: number }) {
  const tone =
    percent >= 100 ? styles.ok : percent >= 50 ? styles.warn : styles.bad;
  return <span className={`${styles.badge} ${tone}`}>{percent.toFixed(1)}%</span>;
}

function ResilienceRow({ label, ok }: { label: string; ok: boolean }) {
  return (
    <div className={styles.resItem}>
      <span>{label}</span>
      <span className={ok ? styles.ok : styles.bad}>
        {ok ? 'Resilient' : 'Not resilient'}
      </span>
    </div>
  );
}

function ResilienceSection({ scope }: { scope: ResilienceScope }) {
  return (
    <section className={styles.card}>
      <h3>Resilience Scope</h3>
      <ResilienceRow label="Any single AZ" ok={scope.azResilient} />
      <ResilienceRow label="Any single Colo" ok={scope.coloResilient} />
      <ResilienceRow label="Any single Row" ok={scope.rowResilient} />
      <div className={styles.tested}>
        {scope.testedAZs?.length ? <p>Tested AZs: {scope.testedAZs.join(', ')}</p> : null}
        {scope.testedColos?.length ? <p>Tested Colos: {scope.testedColos.join(', ')}</p> : null}
        {scope.testedRows?.length ? <p>Tested Rows: {scope.testedRows.join(', ')}</p> : null}
      </div>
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
    </div>
  );
}
