import { useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { adjustStock, getInventory, getInventoryReport } from '../../api/inventoryApi';
import type { InventoryItem, InventoryReport } from '../../types/inventory';
import type { PagedResult } from '../../types/catalog';
import { formatPrice } from '../../utils/format';
import { getErrorMessage } from '../../utils/getErrorMessage';
import Button from '../../components/Button';
import Loader from '../../components/Loader';
import ErrorMessage from '../../components/ErrorMessage';
import SuccessMessage from '../../components/SuccessMessage';
import Pagination from '../../components/Pagination';

// Admin: stock of all products, low stock filter, and stock adjustment.
function AdminInventoryPage() {
  const [report, setReport] = useState<InventoryReport | null>(null);
  const [result, setResult] = useState<PagedResult<InventoryItem> | null>(null);
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');

  const [searchInput, setSearchInput] = useState('');
  const [search, setSearch] = useState('');
  const [lowStockOnly, setLowStockOnly] = useState(false);
  const [page, setPage] = useState(1);
  const [reloadCounter, setReloadCounter] = useState(0);

  // Adjust form (shown when the admin clicks "Adjust" on a row)
  const [adjustItem, setAdjustItem] = useState<InventoryItem | null>(null);
  const [quantityChange, setQuantityChange] = useState('');
  const [reason, setReason] = useState('');

  useEffect(() => {
    getInventoryReport()
      .then((data) => setReport(data))
      .catch((err) => setError(getErrorMessage(err)));

    getInventory(search, lowStockOnly, page)
      .then((data) => setResult(data))
      .catch((err) => setError(getErrorMessage(err)));
  }, [search, lowStockOnly, page, reloadCounter]);

  function handleSearch(event: FormEvent) {
    event.preventDefault();
    setSearch(searchInput.trim());
    setPage(1);
  }

  function openAdjust(item: InventoryItem) {
    setAdjustItem(item);
    setQuantityChange('');
    setReason('');
    setMessage('');
    setError('');
  }

  async function handleAdjust(event: FormEvent) {
    event.preventDefault();
    if (!adjustItem) {
      return;
    }

    setError('');
    try {
      const updated = await adjustStock(adjustItem.productId, Number(quantityChange), reason);
      setMessage(`Stock of "${updated.productName}" is now ${updated.stockQuantity}.`);
      setAdjustItem(null);
      setReloadCounter(reloadCounter + 1);
    } catch (err) {
      setError(getErrorMessage(err));
    }
  }

  function statusBadge(status: string) {
    if (status === 'Out') return <span className="badge badge-red">Out of stock</span>;
    if (status === 'Low') return <span className="badge badge-yellow">Low</span>;
    return <span className="badge badge-green">OK</span>;
  }

  return (
    <div>
      <h1>Inventory</h1>

      {/* ----- Report ----- */}
      {report && (
        <div className="stat-cards">
          <div className="card stat-card"><span>Products</span><strong>{report.totalProducts}</strong></div>
          <div className="card stat-card"><span>Units in stock</span><strong>{report.totalUnits}</strong></div>
          <div className="card stat-card"><span>Stock value</span><strong>{formatPrice(report.totalStockValue)}</strong></div>
          <div className="card stat-card"><span>Low stock</span><strong className="text-warning">{report.lowStockCount}</strong></div>
          <div className="card stat-card"><span>Out of stock</span><strong className="text-danger">{report.outOfStockCount}</strong></div>
        </div>
      )}

      {error && <ErrorMessage message={error} />}
      {message && <SuccessMessage message={message} />}

      {/* ----- Adjust form ----- */}
      {adjustItem && (
        <form className="card form-card status-form" onSubmit={handleAdjust}>
          <h3>Adjust stock: {adjustItem.productName} (now {adjustItem.stockQuantity})</h3>
          <input className="input" type="number" placeholder="+20 or -3" value={quantityChange}
            onChange={(e) => setQuantityChange(e.target.value)} required />
          <input className="input" placeholder="Reason (new delivery, damaged...)" value={reason}
            onChange={(e) => setReason(e.target.value)} required />
          <Button type="submit">Save</Button>
          <Button type="button" variant="secondary" onClick={() => setAdjustItem(null)}>Cancel</Button>
        </form>
      )}

      {/* ----- Filters ----- */}
      <form className="filters" onSubmit={handleSearch}>
        <input className="input" placeholder="Search by name or SKU" value={searchInput}
          onChange={(e) => setSearchInput(e.target.value)} />
        <Button type="submit">Search</Button>
        <label className="checkbox">
          <input type="checkbox" checked={lowStockOnly}
            onChange={(e) => { setLowStockOnly(e.target.checked); setPage(1); }} />
          Only low / out of stock
        </label>
      </form>

      {/* ----- Table ----- */}
      {!result ? (
        <Loader text="Loading inventory..." />
      ) : (
        <>
          <table className="table">
            <thead>
              <tr>
                <th>Product</th>
                <th>SKU</th>
                <th>Stock</th>
                <th>Low stock limit</th>
                <th>Status</th>
                <th>Actions</th>
              </tr>
            </thead>
            <tbody>
              {result.items.map((item) => (
                <tr key={item.productId}>
                  <td>{item.productName} {!item.isActive && <span className="hint">(inactive)</span>}</td>
                  <td>{item.sku}</td>
                  <td><strong>{item.stockQuantity}</strong></td>
                  <td>{item.lowStockThreshold}</td>
                  <td>{statusBadge(item.stockStatus)}</td>
                  <td className="actions">
                    <button className="link-button" onClick={() => openAdjust(item)}>Adjust</button>
                    <Link to={`/admin/inventory/${item.productId}`}>History</Link>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>

          {result.items.length === 0 && <p>No products found.</p>}

          <Pagination page={result.page} totalPages={result.totalPages} onPageChange={setPage} />
        </>
      )}
    </div>
  );
}

export default AdminInventoryPage;
