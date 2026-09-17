import { useEffect, useMemo, useState } from 'react';
import { apiClient } from '../api/apiClient';
import type { ClusterSummary, RealClusterImportResponse } from '../api/types';
import styles from './RealClusterPicker.module.css';

/** Renders a resilience expectation, distinguishing "not expected" from "unknown". */
function expectationLabel(expected: boolean | null | undefined): string {
  if (expected === null || expected === undefined) return 'unknown';
  return expected ? 'expected' : 'not expected';
}

function expectationClass(expected: boolean | null | undefined): string {
  if (expected === null || expected === undefined) return styles.scopeUnknown;
  return expected ? styles.scopeExpected : styles.scopeOutOfScope;
}

interface Props {
  /** Called after a successful import so the parent can refresh its topology list. */
  onImported: (result: RealClusterImportResponse) => void;
  /** Called when the imported topology was activated and a drill should start. */
  onActivated: () => void;
  /** Surfaces errors through the parent's shared feedback area. */
  onError: (messages: string[]) => void;
}

export default function RealClusterPicker({ onImported, onActivated, onError }: Props) {
  const [catalog, setCatalog] = useState<ClusterSummary[]>([]);
  const [loading, setLoading] = useState(false);
  const [busy, setBusy] = useState(false);
  const [search, setSearch] = useState('');
  const [fleet, setFleet] = useState('');
  const [expectedScope, setExpectedScope] = useState<'' | 'az' | 'colo' | 'row'>('');
  const [importableOnly, setImportableOnly] = useState(false);
  const [selected, setSelected] = useState<string | null>(null);
  const [stats, setStats] = useState<RealClusterImportResponse | null>(null);

  useEffect(() => {
    void load(false);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  async function load(refresh: boolean) {
    setLoading(true);
    try {
      const clusters = await apiClient.listRealClusters({ refresh });
      setCatalog(clusters);
    } catch (e: unknown) {
      onError([e instanceof Error ? e.message : String(e)]);
    } finally {
      setLoading(false);
    }
  }

  const fleets = useMemo(
    () => Array.from(new Set(catalog.map((c) => c.fleet).filter(Boolean))).sort(),
    [catalog]
  );

  // Filtering is done client-side so typing stays responsive against the
  // already-cached catalog instead of re-querying on every keystroke.
  const visible = useMemo(() => {
    const needle = search.trim().toLowerCase();
    const expectsScope = (c: ClusterSummary) => {
      switch (expectedScope) {
        case 'az':
          return c.expectedAZResilience === true;
        case 'colo':
          return c.expectedColoResilience === true;
        case 'row':
          return c.expectedRowResilience === true;
        default:
          return true;
      }
    };

    return catalog
      .filter(
        (c) =>
          (!fleet || c.fleet === fleet) &&
          expectsScope(c) &&
          (!importableOnly || c.snapshotAvailable) &&
          (!needle || c.clusterName.toLowerCase().includes(needle))
      )
      // Importable clusters first: everything else cannot be drilled right now.
      .sort((a, b) => Number(b.snapshotAvailable) - Number(a.snapshotAvailable));
  }, [catalog, search, fleet, expectedScope, importableOnly]);

  const importableCount = useMemo(
    () => catalog.filter((c) => c.snapshotAvailable).length,
    [catalog]
  );

  const selectedSummary = useMemo(
    () => catalog.find((c) => c.clusterName === selected) ?? null,
    [catalog, selected]
  );

  async function runImport(opts: { preview?: boolean; activate?: boolean }) {
    if (!selected) return;
    setBusy(true);
    onError([]);
    try {
      const result = await apiClient.importRealCluster({
        clusterName: selected,
        preview: opts.preview,
        activate: opts.activate,
      });
      setStats(result);
      if (!opts.preview) onImported(result);
      if (opts.activate) onActivated();
    } catch (e: unknown) {
      onError([e instanceof Error ? e.message : String(e)]);
    } finally {
      setBusy(false);
    }
  }

  return (
    <section>
      <p className={styles.hint}>
        Import a live topology snapshot from a real cluster and run the drill against
        its actual replica placement. Nodes, partitions and replicas are taken
        verbatim from the snapshot &mdash; nothing is synthesised.
      </p>

      <div className={styles.filters}>
        <label className={styles.field}>
          <span>Search</span>
          <input
            value={search}
            placeholder="Filter by cluster name"
            onChange={(e) => setSearch(e.target.value)}
          />
        </label>
        <label className={styles.field}>
          <span>Fleet</span>
          <select value={fleet} onChange={(e) => setFleet(e.target.value)}>
            <option value="">All</option>
            {fleets.map((f) => (
              <option key={f} value={f}>
                {f}
              </option>
            ))}
          </select>
        </label>
        <label className={styles.field}>
          <span>Resilience expected at</span>
          <select
            value={expectedScope}
            onChange={(e) =>
              setExpectedScope(e.target.value as '' | 'az' | 'colo' | 'row')
            }
          >
            <option value="">Any scope</option>
            <option value="az">AZ</option>
            <option value="colo">Colo</option>
            <option value="row">Row</option>
          </select>
        </label>
        <label className={styles.checkField}>
          <input
            type="checkbox"
            checked={importableOnly}
            onChange={(e) => setImportableOnly(e.target.checked)}
          />
          <span>Importable only</span>
        </label>
        <button
          type="button"
          onClick={() => void load(true)}
          disabled={loading}
          title="Re-fetch the catalog from the source. Search and fleet filter apply instantly and do not need a refresh."
        >
          {loading ? 'Loading…' : 'Refresh'}
        </button>
      </div>

      <p className={styles.count}>
        {loading
          ? 'Loading catalog…'
          : `${visible.length} of ${catalog.length} clusters` +
            (importableCount < catalog.length
              ? ` · ${importableCount} importable right now`
              : '')}
      </p>

      {!loading && catalog.length > 0 && importableCount === 0 && (
        <p className={styles.warn}>
          None of the listed clusters has a partition snapshot available, so no
          import can succeed. In offline mode each cluster needs its own{' '}
          <code>TestData/Kusto/partitions-&lt;cluster&gt;.json</code> fixture, or set{' '}
          <code>ClusterImport:UseKusto=true</code> to query Kusto directly.
        </p>
      )}

      <div className={styles.tableWrap}>
        <table className={styles.table}>
          <thead>
            <tr>
              <th />
              <th>Cluster</th>
              <th>Fleet</th>
              <th className={styles.num}>Partitions</th>
              <th className={styles.num}>AZ / Colo / Row</th>
              <th>Colo resilience</th>
              <th className={styles.num}>Unavailable</th>
              <th>Snapshot</th>
              <th>Import</th>
            </tr>
          </thead>
          <tbody>
            {visible.map((c) => (
              <tr
                key={c.clusterName}
                className={[
                  selected === c.clusterName ? styles.selectedRow : '',
                  c.snapshotAvailable ? '' : styles.unavailableRow,
                ]
                  .filter(Boolean)
                  .join(' ')}
                onClick={() => c.snapshotAvailable && setSelected(c.clusterName)}
              >
                <td>
                  <input
                    type="radio"
                    name="realCluster"
                    checked={selected === c.clusterName}
                    disabled={!c.snapshotAvailable}
                    onChange={() => setSelected(c.clusterName)}
                  />
                </td>
                <td className={styles.nameCell}>{c.clusterName}</td>
                <td>{c.fleet}</td>
                <td className={styles.num}>{c.totalPartitions}</td>
                <td className={styles.num}>
                  {c.distinctAZs} / {c.distinctColos} / {c.distinctRows}
                </td>
                <td>
                  <span className={expectationClass(c.expectedColoResilience)}>
                    {expectationLabel(c.expectedColoResilience)}
                  </span>
                  {c.expectedColoResilience === true &&
                    c.coloNonResilientPartitions > 0 && (
                      <span className={styles.drift}>
                        {' '}
                        {c.coloNonResilientPartitions} at risk
                      </span>
                    )}
                </td>
                <td className={styles.num}>{c.unavailablePartitions}</td>
                <td>
                  {c.isStale ? (
                    <span className={styles.stale} title="Snapshot is older than the freshness threshold">
                      stale
                    </span>
                  ) : (
                    <span className={styles.fresh}>fresh</span>
                  )}
                </td>
                <td>
                  {c.snapshotAvailable ? (
                    <span className={styles.fresh}>ready</span>
                  ) : (
                    <span
                      className={styles.noSnapshot}
                      title="No partition snapshot fixture for this cluster, so it cannot be imported in offline mode"
                    >
                      no snapshot
                    </span>
                  )}
                </td>
              </tr>
            ))}
            {!loading && visible.length === 0 && (
              <tr>
                <td colSpan={9} className={styles.empty}>
                  {catalog.length === 0 ? (
                    <>
                      The cluster catalog is empty. In offline mode this means{' '}
                      <code>TestData/Kusto/cluster-catalog.json</code> is missing or
                      contains no rows.
                    </>
                  ) : (
                    <>
                      No match in the {catalog.length} clusters loaded.
                      {search.trim() && (
                        <>
                          {' '}
                          Nothing contains &ldquo;{search.trim()}&rdquo;.
                        </>
                      )}
                      {fleets.length > 0 && (
                        <>
                          {' '}
                          Available {fleets.length === 1 ? 'fleet' : 'fleets'}:{' '}
                          {fleets.join(', ')}.
                        </>
                      )}
                    </>
                  )}
                </td>
              </tr>
            )}
          </tbody>
        </table>
      </div>

      {selectedSummary && (
        <div className={styles.scopePanel}>
          <strong>{selectedSummary.clusterName}</strong>
          <p className={styles.scopeHint}>
            Drill scopes for this cluster:{' '}
            <span className={expectationClass(selectedSummary.expectedAZResilience)}>
              AZ {expectationLabel(selectedSummary.expectedAZResilience)}
            </span>
            {' · '}
            <span className={expectationClass(selectedSummary.expectedColoResilience)}>
              Colo {expectationLabel(selectedSummary.expectedColoResilience)}
            </span>
            {' · '}
            <span className={expectationClass(selectedSummary.expectedRowResilience)}>
              Row {expectationLabel(selectedSummary.expectedRowResilience)}
            </span>
          </p>
          {selectedSummary.distinctAZs <= 1 && (
            <p className={styles.warn}>
              This cluster spans a single availability zone, so an AZ drill removes
              every node. Expect a total outage; that is a property of the layout,
              not a drill finding.
            </p>
          )}
          {selectedSummary.isStale && (
            <p className={styles.warn}>
              The snapshot for this cluster is stale. Imported results may not
              reflect the cluster&apos;s current state.
            </p>
          )}
        </div>
      )}

      <div className={styles.actions}>
        <button type="button" onClick={() => void runImport({ preview: true })} disabled={busy || !selected}>
          Preview
        </button>
        <button type="button" onClick={() => void runImport({})} disabled={busy || !selected}>
          Import &amp; Save
        </button>
        <button
          type="button"
          className={styles.primary}
          onClick={() => void runImport({ activate: true })}
          disabled={busy || !selected}
        >
          Import &amp; Drill
        </button>
      </div>

      {stats && (
        <div className={styles.stats}>
          <p>
            Imported <strong>{stats.stats.totalPartitions}</strong> partitions,{' '}
            <strong>{stats.stats.totalReplicas}</strong> replicas across{' '}
            <strong>{stats.stats.totalNodes}</strong> nodes (
            {stats.stats.distinctAZs} AZ / {stats.stats.distinctColos} colo /{' '}
            {stats.stats.distinctRows} row)
            {stats.persisted ? '' : ' — preview only, not saved'}.
          </p>
          {(stats.stats.excludedPartitions > 0 || stats.stats.notReadyReplicas > 0) && (
            <p className={styles.baseline}>
              Pre-existing production damage, excluded from drill scoring:{' '}
              <strong>{stats.stats.excludedPartitions}</strong> partitions
              unavailable or deleting, <strong>{stats.stats.notReadyReplicas}</strong>{' '}
              replicas not ready. Drill results therefore reflect only the injected
              failure.
            </p>
          )}
          {stats.warnings.length > 0 && (
            <ul className={styles.warnings}>
              {stats.warnings.map((w, i) => (
                <li key={i}>{w}</li>
              ))}
            </ul>
          )}
        </div>
      )}
    </section>
  );
}
