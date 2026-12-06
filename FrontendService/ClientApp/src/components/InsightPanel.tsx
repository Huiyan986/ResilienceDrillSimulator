import { useState } from 'react';
import { apiClient } from '../api/apiClient';
import {
  FaultDimension,
  FindingSeverity,
  PartitionHealthStatus,
  RiskLevel,
} from '../api/types';
import type {
  AnalystAction,
  DomainImpact,
  DrillInsight,
  LayoutFinding,
  PartitionRisk,
} from '../api/types';
import styles from './InsightPanel.module.css';

const dimensionLabel: Record<FaultDimension, string> = {
  [FaultDimension.AZ]: 'AZ',
  [FaultDimension.Colo]: 'Colo',
  [FaultDimension.Row]: 'Row',
};

const riskLabel: Record<RiskLevel, string> = {
  [RiskLevel.Low]: 'Low',
  [RiskLevel.Medium]: 'Medium',
  [RiskLevel.High]: 'High',
  [RiskLevel.Critical]: 'Critical',
};

const severityLabel: Record<FindingSeverity, string> = {
  [FindingSeverity.Info]: 'Info',
  [FindingSeverity.Warning]: 'Warning',
  [FindingSeverity.Critical]: 'Critical',
};

const statusLabel: Record<PartitionHealthStatus, string> = {
  [PartitionHealthStatus.Healthy]: 'Healthy',
  [PartitionHealthStatus.NoPrimary]: 'No primary',
  [PartitionHealthStatus.QuorumLost]: 'Quorum lost',
  [PartitionHealthStatus.WriteQuorumAtRisk]: 'Read-only (write quorum at risk)',
};

function riskTone(level: RiskLevel) {
  if (level === RiskLevel.Critical) return styles.bad;
  if (level === RiskLevel.High) return styles.warn;
  if (level === RiskLevel.Medium) return styles.notice;
  return styles.ok;
}

function severityTone(severity: FindingSeverity) {
  if (severity === FindingSeverity.Critical) return styles.bad;
  if (severity === FindingSeverity.Warning) return styles.warn;
  return styles.notice;
}

function DomainImpactTable({ impacts }: { impacts: DomainImpact[] }) {
  // Most damaging first — the backend already sorts by remaining readiness.
  const top = impacts.slice(0, 8);
  return (
    <table className={styles.table}>
      <thead>
        <tr>
          <th>Fault domain</th>
          <th>Nodes</th>
          <th>Replicas</th>
          <th>Primaries</th>
          <th>Readiness if lost</th>
          <th>Impacted</th>
        </tr>
      </thead>
      <tbody>
        {top.map((d) => (
          <tr key={`${d.dimension}-${d.value}`}>
            <td>
              <span className={styles.dim}>{dimensionLabel[d.dimension]}</span> {d.value}
              {d.isSinglePointOfFailure && <span className={`${styles.tag} ${styles.bad}`}>SPOF</span>}
            </td>
            <td>{d.nodesInDomain}</td>
            <td>{d.replicasInDomain}</td>
            <td>{d.primariesInDomain}</td>
            <td className={d.readinessAfterPercent >= 100 ? styles.ok : styles.bad}>
              {d.readinessAfterPercent.toFixed(1)}%
            </td>
            <td>{d.impactedPartitions}</td>
          </tr>
        ))}
      </tbody>
    </table>
  );
}

function PartitionRiskTable({ risks }: { risks: PartitionRisk[] }) {
  const notable = risks.filter((r) => r.riskLevel !== RiskLevel.Low);
  const shown = (notable.length > 0 ? notable : risks).slice(0, 12);

  return (
    <table className={styles.table}>
      <thead>
        <tr>
          <th>Partition</th>
          <th>Status</th>
          <th>Alive / quorum</th>
          <th>Risk</th>
          <th>Why</th>
        </tr>
      </thead>
      <tbody>
        {shown.map((r) => (
          <tr key={r.partitionId}>
            <td>
              {r.partitionId}
              <span className={styles.muted}> · {r.serviceName}</span>
            </td>
            <td>{statusLabel[r.status]}</td>
            <td>
              {r.aliveReplicas} / {r.quorumSize}
            </td>
            <td>
              <span className={`${styles.tag} ${riskTone(r.riskLevel)}`}>{riskLabel[r.riskLevel]}</span>
            </td>
            <td className={styles.reason}>{r.reason}</td>
          </tr>
        ))}
      </tbody>
    </table>
  );
}

function FindingList({ findings }: { findings: LayoutFinding[] }) {
  return (
    <ul className={styles.findingList}>
      {findings.map((f) => (
        <li key={f.code} className={styles.finding}>
          <div className={styles.findingHead}>
            <span className={`${styles.tag} ${severityTone(f.severity)}`}>{severityLabel[f.severity]}</span>
            <strong>{f.title}</strong>
            <code className={styles.code}>{f.code}</code>
          </div>
          <p className={styles.detail}>{f.detail}</p>
          {f.evidence.length > 0 && (
            <ul className={styles.evidence}>
              {f.evidence.map((e) => (
                <li key={e}>{e}</li>
              ))}
            </ul>
          )}
          {f.recommendation && <p className={styles.recommendation}>→ {f.recommendation}</p>}
        </li>
      ))}
    </ul>
  );
}

function ActionList({ actions }: { actions: AnalystAction[] }) {
  return (
    <ol className={styles.actionList}>
      {actions.map((a) => (
        <li key={`${a.order}-${a.title}`}>
          <strong>{a.title}</strong>
          <p className={styles.detail}>{a.detail}</p>
        </li>
      ))}
    </ol>
  );
}

export default function InsightPanel({
  reportId,
  initialInsight,
}: {
  reportId: string;
  initialInsight?: DrillInsight | null;
}) {
  const [insight, setInsight] = useState<DrillInsight | null>(initialInsight ?? null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function analyze() {
    setLoading(true);
    setError(null);
    try {
      setInsight(await apiClient.createAnalysis(reportId));
    } catch (e) {
      setError(String(e));
    } finally {
      setLoading(false);
    }
  }

  if (!insight) {
    return (
      <section className={styles.card}>
        <div className={styles.head}>
          <h3>AI Analysis</h3>
          <button className={styles.button} onClick={analyze} disabled={loading}>
            {loading ? 'Analyzing…' : 'Analyze this drill'}
          </button>
        </div>
        <p className={styles.hint}>
          Ranks the most damaging AZ / Colo / Row, flags the partitions at risk, scores the
          layout and drafts a recovery runbook.
        </p>
        {error && <p className={styles.error}>{error}</p>}
      </section>
    );
  }

  const { analysis } = insight;

  return (
    <section className={styles.card}>
      <div className={styles.head}>
        <h3>AI Analysis</h3>
        <div className={styles.headMeta}>
          <span className={styles.tag}>
            Layout score {insight.layoutScore}/100
          </span>
          <span className={styles.muted}>
            {analysis.isFallback ? `${analysis.provider} (no LLM configured)` : analysis.model ?? analysis.provider}
          </span>
          <button className={styles.button} onClick={analyze} disabled={loading}>
            {loading ? 'Analyzing…' : 'Re-analyze'}
          </button>
        </div>
      </div>
      {error && <p className={styles.error}>{error}</p>}

      <p className={styles.summary}>{analysis.summary}</p>

      <h4>Root cause</h4>
      <p className={styles.detail}>{analysis.rootCause}</p>

      <h4>Most impacted fault domains</h4>
      <DomainImpactTable impacts={insight.domainImpacts} />

      <h4>Partitions at risk</h4>
      <PartitionRiskTable risks={insight.partitionRisks} />

      {insight.findings.length > 0 && (
        <>
          <h4>Layout problems</h4>
          <FindingList findings={insight.findings} />
        </>
      )}

      <h4>Recovery runbook</h4>
      <ActionList actions={analysis.recoverySteps} />

      <h4>Optimizations</h4>
      <ActionList actions={analysis.optimizations} />
    </section>
  );
}
