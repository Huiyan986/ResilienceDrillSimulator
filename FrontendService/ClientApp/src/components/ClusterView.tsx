import { useMemo } from 'react';
import type { Cluster, Node } from '../api/types';
import styles from './ClusterView.module.css';

interface ClusterViewProps {
  cluster: Cluster;
  /** Optional set of node names to highlight as affected/lost (e.g. after a drill). */
  affectedNodes?: Set<string>;
}

interface RowGroup {
  row: string;
  nodes: Node[];
}
interface ColoGroup {
  colo: string;
  rows: RowGroup[];
}
interface AzGroup {
  az: string;
  colos: ColoGroup[];
}

function groupTopology(nodes: Node[]): AzGroup[] {
  const azMap = new Map<string, Map<string, Map<string, Node[]>>>();
  for (const node of nodes) {
    if (!azMap.has(node.az)) azMap.set(node.az, new Map());
    const coloMap = azMap.get(node.az)!;
    if (!coloMap.has(node.colo)) coloMap.set(node.colo, new Map());
    const rowMap = coloMap.get(node.colo)!;
    if (!rowMap.has(node.row)) rowMap.set(node.row, []);
    rowMap.get(node.row)!.push(node);
  }

  return [...azMap.entries()]
    .sort(([a], [b]) => a.localeCompare(b))
    .map(([az, coloMap]) => ({
      az,
      colos: [...coloMap.entries()]
        .sort(([a], [b]) => a.localeCompare(b))
        .map(([colo, rowMap]) => ({
          colo,
          rows: [...rowMap.entries()]
            .sort(([a], [b]) => a.localeCompare(b))
            .map(([row, rowNodes]) => ({ row, nodes: rowNodes })),
        })),
    }));
}

export default function ClusterView({ cluster, affectedNodes }: ClusterViewProps) {
  const groups = useMemo(() => groupTopology(cluster.nodes), [cluster.nodes]);

  // Node names that host at least one primary replica.
  const primaryNodes = useMemo(() => {
    const set = new Set<string>();
    for (const p of cluster.partitions) {
      for (const r of p.replicas) {
        if (r.isPrimary && r.node) set.add(r.node.name);
      }
    }
    return set;
  }, [cluster.partitions]);

  return (
    <div className={styles.cluster}>
      <div className={styles.header}>
        <span className={styles.clusterId}>{cluster.clusterId}</span>
        <span className={styles.meta}>
          {cluster.nodes.length} nodes · {cluster.partitions.length} partitions
        </span>
      </div>

      {groups.map((az) => (
        <section key={az.az} className={styles.az}>
          <h3 className={styles.azTitle}>
            <span className={styles.kind}>AZ</span>
            {az.az}
          </h3>
          <div className={styles.coloRow}>
            {az.colos.map((colo) => (
              <div key={colo.colo} className={styles.colo}>
                <h4 className={styles.coloTitle}>
                  <span className={styles.kind}>Colo</span>
                  {colo.colo}
                </h4>
                {colo.rows.map((row) => (
                  <div key={row.row} className={styles.rowGroup}>
                    <span className={styles.rowLabel}>
                      <span className={styles.kind}>Row</span>
                      {row.row && row.row.trim() ? row.row : '—'}
                    </span>
                    <div className={styles.nodes}>
                      {row.nodes.map((node) => {
                        const lost = node.isLost || affectedNodes?.has(node.name);
                        const isPrimary = primaryNodes.has(node.name);
                        return (
                          <div
                            key={node.name}
                            className={[
                              styles.node,
                              lost ? styles.nodeLost : '',
                              isPrimary ? styles.nodePrimary : '',
                            ]
                              .filter(Boolean)
                              .join(' ')}
                            title={`${node.name} (AZ=${node.az} / Colo=${node.colo} / Row=${node.row})${
                              lost ? ' — LOST' : ''
                            }`}
                          >
                            <span className={styles.nodeName}>{node.name}</span>
                            {isPrimary && <span className={styles.badge}>P</span>}
                          </div>
                        );
                      })}
                    </div>
                  </div>
                ))}
              </div>
            ))}
          </div>
        </section>
      ))}

      <div className={styles.legend}>
        <span>
          <i className={`${styles.swatch} ${styles.nodePrimary}`} /> Primary host
        </span>
        <span>
          <i className={`${styles.swatch} ${styles.nodeLost}`} /> Lost / affected
        </span>
      </div>
    </div>
  );
}
