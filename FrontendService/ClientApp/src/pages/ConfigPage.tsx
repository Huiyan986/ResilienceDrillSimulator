import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { apiClient } from '../api/apiClient';
import { PlacementStrategy } from '../api/types';
import type { AppSpec, Cluster, ClusterSpec, NodeGroupSpec } from '../api/types';
import ClusterView from '../components/ClusterView';
import RealClusterPicker from '../components/RealClusterPicker';
import styles from './ConfigPage.module.css';

type Tab = 'live' | 'import' | 'build' | 'saved';

const STRATEGY_OPTIONS: {
  value: PlacementStrategy;
  label: string;
  desc: string;
}[] = [
  {
    value: PlacementStrategy.MaxAZSpread,
    label: 'Max AZ Spread',
    desc: 'Primary-first spread across distinct AZs, rotated per partition — strongest AZ resilience.',
  },
  {
    value: PlacementStrategy.PackByColo,
    label: 'Pack By Colo',
    desc: 'Pack replicas into as few Colos as possible — lower latency, weaker Colo resilience.',
  },
  {
    value: PlacementStrategy.Random,
    label: 'Random',
    desc: 'Randomly distribute replicas across nodes.',
  },
  {
    value: PlacementStrategy.Manual,
    label: 'Manual',
    desc: 'Assign each partition’s replicas to specific nodes yourself.',
  },
];

function strategyDesc(s: PlacementStrategy): string {
  return STRATEGY_OPTIONS.find((o) => o.value === s)?.desc ?? '';
}

function emptyNodeGroup(): NodeGroupSpec {
  return { az: 'AZ1', colo: 'Colo-East', row: 'Row-A', count: 3 };
}

function emptyApp(): AppSpec {
  return {
    serviceName: 'ServiceA',
    partitionCount: 3,
    targetReplicaSetSize: 3,
    strategy: null,
    manualPlacements: [],
  };
}

export default function ConfigPage() {
  const navigate = useNavigate();

  const [tab, setTab] = useState<Tab>('live');

  const [name, setName] = useState('MyTopology');
  const [defaultStrategy, setDefaultStrategy] = useState<PlacementStrategy>(
    PlacementStrategy.MaxAZSpread
  );
  const [nodeGroups, setNodeGroups] = useState<NodeGroupSpec[]>([emptyNodeGroup()]);
  const [apps, setApps] = useState<AppSpec[]>([emptyApp()]);

  const [preview, setPreview] = useState<Cluster | null>(null);
  const [errors, setErrors] = useState<string[]>([]);
  const [busy, setBusy] = useState(false);
  const [savedNames, setSavedNames] = useState<string[]>([]);
  const [notice, setNotice] = useState<string | null>(null);
  const [activeId, setActiveId] = useState<string | null>(null);

  const [manifestXml, setManifestXml] = useState('');
  const [folderPath, setFolderPath] = useState('');

  useEffect(() => {
    refreshTopologies();
    refreshActive();
  }, []);

  function refreshTopologies() {
    apiClient.listTopologies().then(setSavedNames).catch(() => setSavedNames([]));
  }

  function refreshActive() {
    apiClient
      .getCluster()
      .then((c) => setActiveId(c.clusterId))
      .catch(() => setActiveId(null));
  }

  function buildSpec(): ClusterSpec {
    return {
      name,
      nodeGroups,
      explicitNodes: [],
      applications: apps,
      defaultStrategy,
    };
  }

  async function handleApi(action: () => Promise<void>) {
    setBusy(true);
    setErrors([]);
    setNotice(null);
    try {
      await action();
    } catch (e: unknown) {
      const msg = e instanceof Error ? e.message : String(e);
      try {
        const parsed = JSON.parse(msg.replace(/^\d+\s/, ''));
        if (parsed?.errors) setErrors(parsed.errors);
        else setErrors([msg]);
      } catch {
        setErrors([msg]);
      }
    } finally {
      setBusy(false);
    }
  }

  // --- Manual build ---
  const onPreview = () =>
    handleApi(async () => {
      const cluster = await apiClient.buildCluster(buildSpec());
      setPreview(cluster);
      setNotice('Preview built.');
    });

  const onSave = () =>
    handleApi(async () => {
      const cluster = await apiClient.saveTopology(buildSpec());
      setPreview(cluster);
      refreshTopologies();
      setNotice(`Saved topology '${name}'.`);
    });

  const onSaveAndActivate = () =>
    handleApi(async () => {
      await apiClient.saveTopology(buildSpec());
      await apiClient.setActiveTopology(name);
      navigate('/');
    });

  // --- Cluster manifest import ---
  const onImportPreview = () =>
    handleApi(async () => {
      const cluster = await apiClient.importManifestPreview(manifestXml, name || undefined);
      setPreview(cluster);
      setNotice(
        `Parsed ${cluster.nodes.length} nodes / ${cluster.partitions.length} partitions.`
      );
    });

  const onImportSave = () =>
    handleApi(async () => {
      const cluster = await apiClient.importManifest(manifestXml, name || undefined);
      setPreview(cluster);
      refreshTopologies();
      const topoName = name || cluster.clusterId;
      setNotice(`Imported & saved '${topoName}'. Use "Import & Drill" or the Saved tab to activate.`);
    });

  const onImportAndDrill = () =>
    handleApi(async () => {
      const cluster = await apiClient.importManifest(manifestXml, name || undefined);
      const topoName = name || cluster.clusterId;
      await apiClient.setActiveTopology(topoName);
      navigate('/');
    });

  const onImportFolder = () =>
    handleApi(async () => {
      const res = await apiClient.importManifestFolder(folderPath);
      refreshTopologies();
      const errNote = res.errors.length ? ` (${res.errors.length} errors)` : '';
      setNotice(`Imported ${res.imported.length} topologies${errNote}.`);
      if (res.errors.length) setErrors(res.errors);
    });

  // --- Node group / app editing ---
  function updateNodeGroup(i: number, patch: Partial<NodeGroupSpec>) {
    setNodeGroups((prev) => prev.map((g, idx) => (idx === i ? { ...g, ...patch } : g)));
  }
  function removeNodeGroup(i: number) {
    setNodeGroups((prev) => prev.filter((_, idx) => idx !== i));
  }
  function updateApp(i: number, patch: Partial<AppSpec>) {
    setApps((prev) => prev.map((a, idx) => (idx === i ? { ...a, ...patch } : a)));
  }
  function removeApp(i: number) {
    setApps((prev) => prev.filter((_, idx) => idx !== i));
  }

  return (
    <div className={styles.page}>
      <div className={styles.form}>
        <div className={styles.topBar}>
          <h2>Cluster Configuration</h2>
          {activeId && (
            <span className={styles.activeBadge} title="Topology currently used by drills">
              Active: {activeId}
            </span>
          )}
        </div>

        {/* Tabs */}
        <div className={styles.tabs}>
          <button
            type="button"
            className={tab === 'live' ? styles.tabActive : styles.tab}
            onClick={() => setTab('live')}
          >
            From live cluster
          </button>
          <button
            type="button"
            className={tab === 'import' ? styles.tabActive : styles.tab}
            onClick={() => setTab('import')}
          >
            From manifest
          </button>
          <button
            type="button"
            className={tab === 'build' ? styles.tabActive : styles.tab}
            onClick={() => setTab('build')}
          >
            Build manually
          </button>
          <button
            type="button"
            className={tab === 'saved' ? styles.tabActive : styles.tab}
            onClick={() => setTab('saved')}
          >
            Saved topologies{savedNames.length ? ` (${savedNames.length})` : ''}
          </button>
        </div>

        {/* Shared feedback */}
        {errors.length > 0 && (
          <ul className={styles.errors}>
            {errors.map((err, i) => (
              <li key={i}>{err}</li>
            ))}
          </ul>
        )}
        {notice && <p className={styles.notice}>{notice}</p>}

        {/* ---------- LIVE CLUSTER TAB ---------- */}
        {tab === 'live' && (
          <RealClusterPicker
            onImported={(result) => {
              setPreview(result.cluster);
              refreshTopologies();
              setNotice(
                result.persisted
                  ? `Imported & saved '${result.topologyName}'.`
                  : `Previewed '${result.topologyName}' (not saved).`
              );
            }}
            onActivated={() => navigate('/')}
            onError={setErrors}
          />
        )}

        {/* ---------- IMPORT TAB ---------- */}
        {tab === 'import' && (
          <section>
            <p className={styles.hint}>
              Turn a real Service Fabric cluster into a drill topology. Paste its{' '}
              <code>ClusterManifest.xml</code> (e.g. cloned from winfab-WARP{' '}
              <code>/src/config</code>) or point at a local folder. Nodes are mapped by
              FaultDomain (<code>fd:/AZ/Colo/Row</code>) and a sample app is auto-generated
              so drills can run.
            </p>

            <label className={styles.field}>
              <span>Save as name (optional — defaults to the manifest cluster name)</span>
              <input value={name} onChange={(e) => setName(e.target.value)} />
            </label>

            <label className={styles.field}>
              <span>Paste ClusterManifest.xml</span>
              <textarea
                className={styles.manifestBox}
                placeholder="<ClusterManifest ...> ... </ClusterManifest>"
                value={manifestXml}
                onChange={(e) => setManifestXml(e.target.value)}
              />
            </label>
            <div className={styles.actions}>
              <button type="button" onClick={onImportPreview} disabled={busy}>
                Preview
              </button>
              <button type="button" onClick={onImportSave} disabled={busy}>
                Import & Save
              </button>
              <button type="button" className={styles.primary} onClick={onImportAndDrill} disabled={busy}>
                Import & Drill →
              </button>
            </div>

            <div className={styles.divider}>or</div>

            <label className={styles.field}>
              <span>Import all manifests under a local folder (recursive)</span>
              <input
                placeholder="C:\\path\\to\\winfab-WARP\\src\\config"
                value={folderPath}
                onChange={(e) => setFolderPath(e.target.value)}
              />
            </label>
            <button type="button" onClick={onImportFolder} disabled={busy}>
              Scan & Import folder
            </button>
          </section>
        )}

        {/* ---------- BUILD TAB ---------- */}
        {tab === 'build' && (
          <section>
            <p className={styles.hint}>
              Build a hypothetical cluster from scratch: define node groups by dimension
              (AZ/Colo/Row × count) and the applications deployed on it.
            </p>

            <label className={styles.field}>
              <span>Topology name</span>
              <input value={name} onChange={(e) => setName(e.target.value)} />
            </label>

            <label className={styles.field}>
              <span>Default placement strategy</span>
              <select
                value={defaultStrategy}
                onChange={(e) => setDefaultStrategy(Number(e.target.value))}
              >
                {STRATEGY_OPTIONS.map((o) => (
                  <option key={o.value} value={o.value}>
                    {o.label}
                  </option>
                ))}
              </select>
              <small className={styles.fieldHint}>{strategyDesc(defaultStrategy)}</small>
            </label>

            <div className={styles.sectionHead}>
              <h3>Node groups</h3>
              <button type="button" onClick={() => setNodeGroups((p) => [...p, emptyNodeGroup()])}>
                + Add
              </button>
            </div>
            <p className={styles.hint}>Each group generates <code>Count</code> nodes at AZ / Colo / Row.</p>
            {nodeGroups.map((g, i) => (
              <div key={i} className={styles.rowCard}>
                <input className={styles.sm} placeholder="AZ" value={g.az}
                  onChange={(e) => updateNodeGroup(i, { az: e.target.value })} />
                <input className={styles.sm} placeholder="Colo" value={g.colo}
                  onChange={(e) => updateNodeGroup(i, { colo: e.target.value })} />
                <input className={styles.sm} placeholder="Row" value={g.row}
                  onChange={(e) => updateNodeGroup(i, { row: e.target.value })} />
                <input className={styles.xs} type="number" min={1} value={g.count}
                  onChange={(e) => updateNodeGroup(i, { count: Number(e.target.value) })} />
                <button type="button" className={styles.del} onClick={() => removeNodeGroup(i)}>×</button>
              </div>
            ))}

            <div className={styles.sectionHead}>
              <h3>Applications</h3>
              <button type="button" onClick={() => setApps((p) => [...p, emptyApp()])}>
                + Add
              </button>
            </div>
            <p className={styles.hint}>Service name · P = partitions · R = replicas per partition · placement strategy.</p>
            {apps.map((a, i) => (
              <div key={i} className={styles.rowCard}>
                <input className={styles.md} placeholder="Service" value={a.serviceName}
                  onChange={(e) => updateApp(i, { serviceName: e.target.value })} />
                <label className={styles.inlineNum}>
                  P
                  <input className={styles.xs} type="number" min={1} value={a.partitionCount}
                    onChange={(e) => updateApp(i, { partitionCount: Number(e.target.value) })} />
                </label>
                <label className={styles.inlineNum}>
                  R
                  <input className={styles.xs} type="number" min={1} value={a.targetReplicaSetSize}
                    onChange={(e) => updateApp(i, { targetReplicaSetSize: Number(e.target.value) })} />
                </label>
                <select className={styles.sm} value={a.strategy ?? ''}
                  onChange={(e) => updateApp(i, { strategy: e.target.value === '' ? null : Number(e.target.value) })}>
                  <option value="">(default)</option>
                  {STRATEGY_OPTIONS.map((o) => (
                    <option key={o.value} value={o.value}>{o.label}</option>
                  ))}
                </select>
                <button type="button" className={styles.del} onClick={() => removeApp(i)}>×</button>
              </div>
            ))}

            <div className={styles.actions}>
              <button type="button" onClick={onPreview} disabled={busy}>Preview</button>
              <button type="button" onClick={onSave} disabled={busy}>Save</button>
              <button type="button" className={styles.primary} onClick={onSaveAndActivate} disabled={busy}>
                Save & Drill →
              </button>
            </div>
          </section>
        )}

        {/* ---------- SAVED TAB ---------- */}
        {tab === 'saved' && (
          <section>
            <p className={styles.hint}>
              Reuse a previously saved or imported topology. Activate one to make it the
              target that drills run against.
            </p>
            {savedNames.length === 0 ? (
              <p className={styles.muted}>
                No saved topologies yet. Import a cluster or build one, then Save.
              </p>
            ) : (
              <ul className={styles.savedList}>
                {savedNames.map((n) => (
                  <li key={n} className={n === activeId ? styles.savedActive : undefined}>
                    <span className={styles.savedName}>
                      {n}
                      {n === activeId && <span className={styles.activeTag}>ACTIVE</span>}
                    </span>
                    <button
                      type="button"
                      onClick={() =>
                        handleApi(async () => {
                          await apiClient.setActiveTopology(n);
                          refreshActive();
                          setNotice(`'${n}' is now active.`);
                        })
                      }
                    >
                      Activate
                    </button>
                    <button
                      type="button"
                      onClick={() =>
                        handleApi(async () => {
                          await apiClient.setActiveTopology(n);
                          navigate('/');
                        })
                      }
                    >
                      Drill →
                    </button>
                    <button
                      type="button"
                      className={styles.del}
                      onClick={() =>
                        handleApi(async () => {
                          await apiClient.deleteTopology(n);
                          refreshTopologies();
                        })
                      }
                    >
                      Delete
                    </button>
                  </li>
                ))}
              </ul>
            )}
          </section>
        )}
      </div>

      <div className={styles.viewer}>
        {preview ? (
          <ClusterView cluster={preview} />
        ) : (
          <p className={styles.hint}>Preview a topology to see its structure here.</p>
        )}
      </div>
    </div>
  );
}
