import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { getMyOrders } from '../../api/orderApi';
import type { OrderListItem } from '../../types/order';
import type { PagedResult } from '../../types/catalog';
import { formatDate, formatPrice } from '../../utils/format';
import { getErrorMessage } from '../../utils/getErrorMessage';
import Loader from '../../components/Loader';
import ErrorMessage from '../../components/ErrorMessage';
import StatusBadge from '../../components/StatusBadge';
import Pagination from '../../components/Pagination';

// Customer: list of my orders (newest first).
function MyOrdersPage() {
  const [result, setResult] = useState<PagedResult<OrderListItem> | null>(null);
  const [page, setPage] = useState(1);
  const [error, setError] = useState('');

  // Load again when the page number changes.
  useEffect(() => {
    getMyOrders(page)
      .then((data) => setResult(data))
      .catch((err) => setError(getErrorMessage(err)));
  }, [page]);

  if (!result) {
    return error ? <ErrorMessage message={error} /> : <Loader text="Loading orders..." />;
  }

  const orders = result.items;

  return (
    <div>
      <h1>My orders</h1>

      {error && <ErrorMessage message={error} />}

      {orders.length === 0 ? (
        <p>You have no orders yet. <Link to="/">Start shopping</Link></p>
      ) : (
        <table className="table">
          <thead>
            <tr>
              <th>Order number</th>
              <th>Date</th>
              <th>Items</th>
              <th>Total</th>
              <th>Status</th>
              <th></th>
            </tr>
          </thead>
          <tbody>
            {orders.map((order) => (
              <tr key={order.id}>
                <td>{order.orderNumber}</td>
                <td>{formatDate(order.createdAt)}</td>
                <td>{order.itemCount}</td>
                <td>{formatPrice(order.total)}</td>
                <td><StatusBadge status={order.status} /></td>
                <td><Link to={`/orders/${order.id}`}>View</Link></td>
              </tr>
            ))}
          </tbody>
        </table>
      )}

      <Pagination page={result.page} totalPages={result.totalPages} onPageChange={setPage} />
    </div>
  );
}

export default MyOrdersPage;
