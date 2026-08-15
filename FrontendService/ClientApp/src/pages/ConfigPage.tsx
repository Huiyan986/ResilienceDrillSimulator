import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { apiClient } from '../api/apiClient';
import { PlacementStrategy } from '../api/types';
import type { AppSpec, Cluster, ClusterSpec, NodeGroupSpec } from '../api/types';
import ClusterView from '../components/ClusterView';
import UpgradeStatusPanel from '../components/UpgradeStatusPanel';
import styles from './ConfigPage.module.css';

const STRATEGY_OPTIONS: { value: PlacementStrategy; label: string }[] = [
  { value: PlacementStrategy.MaxAZSpread, label: 'Max AZ Spread' },
  { value: PlacementStrategy.PackByColo, label: 'Pack By Colo' },
  { value: PlacementStrategy.Random, label: 'Random' },
  { value: PlacementStrategy.Manual, label: 'Manual' },
];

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

  useEffect(() => {
    refreshTopologies();
  }, []);

  function refreshTopologies() {
    apiClient.listTopologies().then(setSavedNames).catch(() => setSavedNames([]));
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
      // Surface backend validation errors when present.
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

  // --- Node group editing ---
  function updateNodeGroup(i: number, patch: Partial<NodeGroupSpec>) {
    setNodeGroups((prev) => prev.map((g, idx) => (idx === i ? { ...g, ...patch } : g)));
  }
  function removeNodeGroup(i: number) {
    setNodeGroups((prev) => prev.filter((_, idx) => idx !== i));
  }

  // --- App editing ---
  function updateApp(i: number, patch: Partial<AppSpec>) {
    setApps((prev) => prev.map((a, idx) => (idx === i ? { ...a, ...patch } : a)));
  }
  function removeApp(i: number) {
    setApps((prev) => prev.filter((_, idx) => idx !== i));
  }

  return (
    <div className={styles.page}>
      <div className={styles.form}>
        <h2>Cluster Configuration</h2>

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
        </label>

        <section className={styles.section}>
          <div className={styles.sectionHead}>
            <h3>Node groups</h3>
            <button type="button" onClick={() => setNodeGroups((p) => [...p, emptyNodeGroup()])}>
              + Add
            </button>
          </div>
          {nodeGroups.map((g, i) => (
            <div key={i} className={styles.rowCard}>
              <input
                className={styles.sm}
                placeholder="AZ"
                value={g.az}
                onChange={(e) => updateNodeGroup(i, { az: e.target.value })}
              />
              <input
                className={styles.sm}
                placeholder="Colo"
                value={g.colo}
                onChange={(e) => updateNodeGroup(i, { colo: e.target.value })}
              />
              <input
                className={styles.sm}
                placeholder="Row"
                value={g.row}
                onChange={(e) => updateNodeGroup(i, { row: e.target.value })}
              />
              <input
                className={styles.xs}
                type="number"
                min={1}
                value={g.count}
                onChange={(e) => updateNodeGroup(i, { count: Number(e.target.value) })}
              />
              <button type="button" className={styles.del} onClick={() => removeNodeGroup(i)}>
                ×
              </button>
            </div>
          ))}
        </section>

        <section className={styles.section}>
          <div className={styles.sectionHead}>
            <h3>Applications</h3>
            <button type="button" onClick={() => setApps((p) => [...p, emptyApp()])}>
              + Add
            </button>
          </div>
          {apps.map((a, i) => (
            <div key={i} className={styles.rowCard}>
              <input
                className={styles.md}
                placeholder="Service"
                value={a.serviceName}
                onChange={(e) => updateApp(i, { serviceName: e.target.value })}
              />
              <label className={styles.inlineNum}>
                P
                <input
                  className={styles.xs}
                  type="number"
                  min={1}
                  value={a.partitionCount}
                  onChange={(e) => updateApp(i, { partitionCount: Number(e.target.value) })}
                />
              </label>
              <label className={styles.inlineNum}>
                R
                <input
                  className={styles.xs}
                  type="number"
                  min={1}
                  value={a.targetReplicaSetSize}
                  onChange={(e) =>
                    updateApp(i, { targetReplicaSetSize: Number(e.target.value) })
                  }
                />
              </label>
              <select
                className={styles.sm}
                value={a.strategy ?? ''}
                onChange={(e) =>
                  updateApp(i, {
                    strategy: e.target.value === '' ? null : Number(e.target.value),
                  })
                }
              >
                <option value="">(default)</option>
                {STRATEGY_OPTIONS.map((o) => (
                  <option key={o.value} value={o.value}>
                    {o.label}
                  </option>
                ))}
              </select>
              <button type="button" className={styles.del} onClick={() => removeApp(i)}>
                ×
              </button>
            </div>
          ))}
        </section>

        {errors.length > 0 && (
          <ul className={styles.errors}>
            {errors.map((err, i) => (
              <li key={i}>{err}</li>
            ))}
          </ul>
        )}
        {notice && <p className={styles.notice}>{notice}</p>}

        <div className={styles.actions}>
          <button type="button" onClick={onPreview} disabled={busy}>
            Preview
          </button>
          <button type="button" onClick={onSave} disabled={busy}>
            Save
          </button>
          <button type="button" className={styles.primary} onClick={onSaveAndActivate} disabled={busy}>
            Save & Activate → Drill
          </button>
        </div>

        {savedNames.length > 0 && (
          <div className={styles.saved}>
            <h4>Saved topologies</h4>
            <ul>
              {savedNames.map((n) => (
                <li key={n}>
                  <span>{n}</span>
                  <button
                    type="button"
                    onClick={() =>
                      handleApi(async () => {
                        await apiClient.setActiveTopology(n);
                        setNotice(`'${n}' is now active.`);
                      })
                    }
                  >
                    Activate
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
          </div>
        )}
      </div>

      <div className={styles.viewer}>
        {preview ? (
          <ClusterView cluster={preview} />
        ) : (
          <p className={styles.hint}>Configure a topology and click Preview.</p>
        )}
        <UpgradeStatusPanel />
      </div>
    </div>
  );
}
