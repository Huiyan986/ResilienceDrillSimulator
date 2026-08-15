import { useEffect, useState } from 'react';
import { apiClient } from '../api/apiClient';
import type { UpgradeStatus } from '../api/types';
import styles from './UpgradeStatusPanel.module.css';

/**
 * Polls the read-only SF upgrade progress endpoint and renders UD progress.
 * When not running inside a cluster the endpoint reports Available=false and the
 * panel shows a neutral "not available" message.
 */
export default function UpgradeStatusPanel() {
  const [status, setStatus] = useState<UpgradeStatus | null>(null);

  useEffect(() => {
    let active = true;
    const poll = () =>
      apiClient
        .getUpgradeStatus()
        .then((s) => active && setStatus(s))
        .catch(() => active && setStatus(null));

    poll();
    const timer = setInterval(poll, 5000);
    return () => {
      active = false;
      clearInterval(timer);
    };
  }, []);

  if (!status) {
    return null;
  }

  if (!status.available) {
    return (
      <div className={styles.panel}>
        <h4>Upgrade Status</h4>
        <p className={styles.muted}>Not available (no Service Fabric cluster).</p>
      </div>
    );
  }

  const completed = status.completedUpgradeDomains.length;
  const pending = status.pendingUpgradeDomains.length;
  const total = completed + pending;
  const pct = total > 0 ? Math.round((completed / total) * 100) : 100;

  const tone = status.inProgress
    ? styles.inProgress
    : status.upgradeState === 'Failed'
    ? styles.failed
    : styles.done;

  return (
    <div className={styles.panel}>
      <h4>Upgrade Status</h4>
      <div className={styles.row}>
        <span className={`${styles.badge} ${tone}`}>
          {status.upgradeState ?? 'Unknown'}
        </span>
        {status.targetAppTypeVersion && (
          <span className={styles.version}>→ v{status.targetAppTypeVersion}</span>
        )}
      </div>

      {total > 0 && (
        <>
          <div className={styles.progressTrack}>
            <div className={styles.progressFill} style={{ width: `${pct}%` }} />
          </div>
          <p className={styles.udLine}>
            UD {completed}/{total} completed
            {status.currentUpgradeDomain && status.inProgress
              ? ` · current: ${status.currentUpgradeDomain}`
              : ''}
          </p>
        </>
      )}

      {status.failureReason && (
        <p className={styles.failReason}>Failure: {status.failureReason}</p>
      )}
    </div>
  );
}
