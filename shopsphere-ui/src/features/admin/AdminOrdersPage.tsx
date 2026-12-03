import { useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { getAllOrders } from '../../api/orderApi';
import type { OrderListItem } from '../../types/order';
import { ORDER_STATUSES } from '../../types/order';
import type { PagedResult } from '../../types/catalog';
import { formatDate, formatPrice } from '../../utils/format';
import { getErrorMessage } from '../../utils/getErrorMessage';
import Button from '../../components/Button';
import Loader from '../../components/Loader';
import ErrorMessage from '../../components/ErrorMessage';
import Pagination from '../../components/Pagination';
import StatusBadge from '../../components/StatusBadge';

// Staff: all orders, with status filter and search.
function AdminOrdersPage() {
  const [result, setResult] = useState<PagedResult<OrderListItem> | null>(null);
  const [error, setError] = useState('');

  const [status, setStatus] = useState('');
  const [searchInput, setSearchInput] = useState('');
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);

  // Load again every time the filter, search or page changes.
  useEffect(() => {
    getAllOrders(status, search, page)
      .then((data) => {
        setResult(data);
        setError('');
      })
      .catch((err) => setError(getErrorMessage(err)));
  }, [status, search, page]);

  function handleSearch(event: FormEvent) {
    event.preventDefault();
    setSearch(searchInput.trim());
    setPage(1);
  }

  return (
    <div>
      <h1>Orders</h1>

      <form className="filters" onSubmit={handleSearch}>
        <select className="input" value={status} onChange={(e) => { setStatus(e.target.value); setPage(1); }}>
          <option value="">All statuses</option>
          {ORDER_STATUSES.map((s) => (
            <option key={s} value={s}>{s}</option>
          ))}
        </select>

        <input className="input" placeholder="Order number or email" value={searchInput}
          onChange={(e) => setSearchInput(e.target.value)} />
        <Button type="submit">Search</Button>
      </form>

      {error && <ErrorMessage message={error} />}

      {!result ? (
        <Loader text="Loading orders..." />
      ) : (
        <>
          <table className="table">
            <thead>
              <tr>
                <th>Order number</th>
                <th>Date</th>
                <th>Customer</th>
                <th>Items</th>
                <th>Total</th>
                <th>Status</th>
                <th></th>
              </tr>
            </thead>
            <tbody>
              {result.items.map((order) => (
                <tr key={order.id}>
                  <td>{order.orderNumber}</td>
                  <td>{formatDate(order.createdAt)}</td>
                  <td>{order.customerName}<br /><span className="hint">{order.customerEmail}</span></td>
                  <td>{order.itemCount}</td>
                  <td>{formatPrice(order.total)}</td>
                  <td><StatusBadge status={order.status} /></td>
                  <td><Link to={`/admin/orders/${order.id}`}>Open</Link></td>
                </tr>
              ))}
            </tbody>
          </table>

          {result.items.length === 0 && <p>No orders found.</p>}

          <Pagination page={result.page} totalPages={result.totalPages} onPageChange={setPage} />
        </>
      )}
    </div>
  );
}

export default AdminOrdersPage;
