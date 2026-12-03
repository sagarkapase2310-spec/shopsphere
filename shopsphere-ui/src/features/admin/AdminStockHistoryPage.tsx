import { useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { Link, useParams } from 'react-router-dom';
import { getStockHistory, setLowStockThreshold } from '../../api/inventoryApi';
import { getProductForAdmin } from '../../api/productApi';
import type { InventoryTransaction } from '../../types/inventory';
import type { ProductDetails } from '../../types/catalog';
import { formatDate } from '../../utils/format';
import { getErrorMessage } from '../../utils/getErrorMessage';
import Button from '../../components/Button';
import Loader from '../../components/Loader';
import ErrorMessage from '../../components/ErrorMessage';
import SuccessMessage from '../../components/SuccessMessage';

// Admin: stock history of one product + its low stock limit.
function AdminStockHistoryPage() {
  const { productId } = useParams();

  const [product, setProduct] = useState<ProductDetails | null>(null);
  const [history, setHistory] = useState<InventoryTransaction[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');
  const [threshold, setThreshold] = useState('');

  useEffect(() => {
    Promise.all([getProductForAdmin(Number(productId)), getStockHistory(Number(productId))])
      .then(([productData, historyData]) => {
        setProduct(productData);
        setThreshold(String(productData.lowStockThreshold));
        setHistory(historyData);
      })
      .catch((err) => setError(getErrorMessage(err)))
      .finally(() => setLoading(false));
  }, [productId]);

  async function handleSaveThreshold(event: FormEvent) {
    event.preventDefault();
    setError('');
    setMessage('');
    try {
      const updated = await setLowStockThreshold(Number(productId), Number(threshold));
      setMessage(`Low stock limit saved: ${updated.lowStockThreshold}.`);
    } catch (err) {
      setError(getErrorMessage(err));
    }
  }

  // Easy-to-read names for the change types.
  function typeLabel(type: string) {
    if (type === 'InitialStock') return 'First stock';
    if (type === 'OrderPlaced') return 'Order placed';
    if (type === 'OrderReleased') return 'Order cancelled (stock back)';
    if (type === 'AdminAdjustment') return 'Admin adjustment';
    return type;
  }

  if (loading) {
    return <Loader text="Loading history..." />;
  }

  return (
    <div>
      <Link to="/admin/inventory">← Inventory</Link>

      <h1>Stock history: {product?.name}</h1>
      <p>SKU: {product?.sku} &nbsp;|&nbsp; Stock now: <strong>{product?.stockQuantity}</strong></p>

      {error && <ErrorMessage message={error} />}
      {message && <SuccessMessage message={message} />}

      <form className="card form-card status-form" onSubmit={handleSaveThreshold}>
        <h3>Low stock limit</h3>
        <input className="input" type="number" min="0" value={threshold}
          onChange={(e) => setThreshold(e.target.value)} required />
        <Button type="submit">Save</Button>
        <span className="hint">The product shows as "Low" when stock is at this number or lower.</span>
      </form>

      <table className="table">
        <thead>
          <tr>
            <th>Date</th>
            <th>Type</th>
            <th>Change</th>
            <th>Stock after</th>
            <th>Note</th>
          </tr>
        </thead>
        <tbody>
          {history.map((h) => (
            <tr key={h.id}>
              <td>{formatDate(h.createdAt)}</td>
              <td>{typeLabel(h.type)}</td>
              <td className={h.quantityChange > 0 ? 'text-success' : 'text-danger'}>
                {h.quantityChange > 0 ? `+${h.quantityChange}` : h.quantityChange}
              </td>
              <td>{h.stockAfter}</td>
              <td>
                {h.note}
                {h.orderId && <> (<Link to={`/admin/orders/${h.orderId}`}>open order</Link>)</>}
              </td>
            </tr>
          ))}
        </tbody>
      </table>

      {history.length === 0 && <p>No stock changes yet.</p>}
    </div>
  );
}

export default AdminStockHistoryPage;
