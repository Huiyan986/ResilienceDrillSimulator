import { useEffect, useState } from 'react';
import { Link, Route, Routes } from 'react-router-dom';
import { apiClient } from './api/apiClient';
import DrillPage from './pages/DrillPage';
import ResultPage from './pages/ResultPage';
import styles from './App.module.css';

function HealthBadge() {
  const [status, setStatus] = useState<'loading' | 'healthy' | 'unhealthy'>(
    'loading'
  );

  useEffect(() => {
    let active = true;
    apiClient
      .getHealth()
      .then((h) => active && setStatus(h.status === 'Healthy' ? 'healthy' : 'unhealthy'))
      .catch(() => active && setStatus('unhealthy'));
    return () => {
      active = false;
    };
  }, []);

  const label =
    status === 'loading' ? 'Checking…' : status === 'healthy' ? 'Healthy' : 'Unhealthy';

  return (
    <span className={`${styles.health} ${styles[status]}`} title="Service health">
      <i className={styles.dot} /> {label}
    </span>
  );
}

export default function App() {
  return (
    <div className={styles.app}>
      <header className={styles.header}>
        <Link to="/" className={styles.brand}>
          🚀 Resilience Drill Simulator
        </Link>
        <HealthBadge />
      </header>

      <main className={styles.main}>
        <Routes>
          <Route path="/" element={<DrillPage />} />
          <Route path="/result/:id" element={<ResultPage />} />
        </Routes>
      </main>
    </div>
  );
}
