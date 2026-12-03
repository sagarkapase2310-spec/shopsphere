import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { useAuth } from '../auth/useAuth';
import { getHealth } from '../../api/healthApi';
import { getDashboard } from '../../api/reportApi';
import type { HealthResponse } from '../../types/health';
import type { Dashboard } from '../../types/report';
import { ADMIN_ROLES } from '../../types/auth';
import { formatPrice } from '../../utils/format';
import { getErrorMessage } from '../../utils/getErrorMessage';
import ErrorMessage from '../../components/ErrorMessage';
import Loader from '../../components/Loader';
import MonthlySalesChart from './MonthlySalesChart';

// Admin home page: business numbers, monthly sales, best sellers, low stock.
function AdminDashboardPage() {
  const { user, hasRole } = useAuth();
  const isAdmin = hasRole(...ADMIN_ROLES); // support agents do not see business numbers

  const [dashboard, setDashboard] = useState<Dashboard | null>(null);
  const [health, setHealth] = useState<HealthResponse | null>(null);
  const [error, setError] = useState('');

  useEffect(() => {
    getHealth()
      .then((data) => setHealth(data))
      .catch(() => setError('Could not reach the API.'));
  }, []);

  useEffect(() => {
    if (isAdmin) {
      getDashboard()
        .then((data) => setDashboard(data))
        .catch((err) => setError(getErrorMessage(err)));
    }
  }, [isAdmin]);

  return (
    <div>
      <h1>Admin Dashboard</h1>
      <p>Welcome, {user?.firstName}. Your role: {user?.roles.join(', ')}</p>

      {error && <ErrorMessage message={error} />}

      {isAdmin && !dashboard && !error && <Loader text="Loading dashboard..." />}

      {dashboard && (
        <>
          {/* ----- Numbers ----- */}
          <div className="stat-cards">
            <div className="card stat-card"><span>Revenue</span><strong>{formatPrice(dashboard.totalRevenue)}</strong></div>
            <div className="card stat-card"><span>Total orders</span><strong>{dashboard.totalOrders}</strong></div>
            <div className="card stat-card"><span>Pending</span><strong>{dashboard.pendingOrders}</strong></div>
            <div className="card stat-card"><span>Delivered</span><strong>{dashboard.deliveredOrders}</strong></div>
            <div className="card stat-card"><span>Cancelled</span><strong>{dashboard.cancelledOrders}</strong></div>
            <div className="card stat-card"><span>Customers</span><strong>{dashboard.totalCustomers}</strong></div>
          </div>
          <p className="hint">Revenue counts orders that are Confirmed, Processing, Shipped or Delivered.</p>

          {/* ----- Monthly sales chart ----- */}
          <MonthlySalesChart months={dashboard.monthlySales} />

          <div className="dashboard-columns">
            {/* ----- Best sellers ----- */}
            <div className="card">
              <h3>Best-selling products</h3>
              {dashboard.bestSellers.length === 0 ? (
                <p className="hint">No sales yet.</p>
              ) : (
                <table className="table">
                  <thead><tr><th>Product</th><th>Sold</th><th>Revenue</th></tr></thead>
                  <tbody>
                    {dashboard.bestSellers.map((b) => (
                      <tr key={b.productId}>
                        <td>{b.productName}</td>
                        <td>{b.quantitySold}</td>
                        <td>{formatPrice(b.revenue)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              )}
            </div>

            {/* ----- Low stock ----- */}
            <div className="card">
              <h3>Low stock</h3>
              {dashboard.lowStockProducts.length === 0 ? (
                <p className="hint">All products have enough stock.</p>
              ) : (
                <table className="table">
                  <thead><tr><th>Product</th><th>Stock</th><th>Limit</th></tr></thead>
                  <tbody>
                    {dashboard.lowStockProducts.map((p) => (
                      <tr key={p.productId}>
                        <td><Link to={`/admin/inventory/${p.productId}`}>{p.productName}</Link></td>
                        <td className={p.stockQuantity === 0 ? 'text-danger' : 'text-warning'}>{p.stockQuantity}</td>
                        <td>{p.lowStockThreshold}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              )}
            </div>
          </div>
        </>
      )}

      {/* ----- System status ----- */}
      <div className="card">
        <h3>System status</h3>
        {health && (
          <ul>
            <li>API: {health.status}</li>
            <li>Database: {health.database}</li>
            <li>Environment: {health.environment}</li>
          </ul>
        )}
      </div>
    </div>
  );
}

export default AdminDashboardPage;
