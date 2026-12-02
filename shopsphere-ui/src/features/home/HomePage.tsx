import { useEffect, useState } from 'react';
import { getHealth } from '../../api/healthApi';
import type { HealthResponse } from '../../types/health';
import Button from '../../components/Button';
import Loader from '../../components/Loader';
import ErrorMessage from '../../components/ErrorMessage';

// Home page. For now it only checks that React can talk to the API.
function HomePage() {
  const [health, setHealth] = useState<HealthResponse | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState('');

  async function checkApi() {
    setLoading(true);
    setError('');

    try {
      const data = await getHealth();
      setHealth(data);
    } catch {
      setHealth(null);
      setError('Could not reach the API. Is the backend running?');
    } finally {
      setLoading(false);
    }
  }

  // Call the API once when the page opens.
  useEffect(() => {
    checkApi();
  }, []);

  return (
    <div>
      <h1>Welcome to ShopSphere</h1>

      <div className="card">
        <h3>API status</h3>

        {loading && <Loader text="Checking API..." />}

        {error && <ErrorMessage message={error} />}

        {health && !loading && (
          <ul>
            <li>Status: {health.status}</li>
            <li>Database: {health.database}</li>
            <li>Environment: {health.environment}</li>
            <li>Server time (UTC): {health.serverTimeUtc}</li>
          </ul>
        )}

        <Button onClick={checkApi} disabled={loading}>Check again</Button>
      </div>
    </div>
  );
}

export default HomePage;
