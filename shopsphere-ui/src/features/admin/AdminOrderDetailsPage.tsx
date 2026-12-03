import { useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { Link, useParams } from 'react-router-dom';
import { changeOrderStatus, getOrder } from '../../api/orderApi';
import { getOrderPayments, refundPayment, verifyPayment } from '../../api/paymentApi';
import type { OrderDetails } from '../../types/order';
import type { Payment } from '../../types/payment';
import { ADMIN_ROLES } from '../../types/auth';
import { useAuth } from '../auth/useAuth';
import { formatDate } from '../../utils/format';
import { getErrorMessage } from '../../utils/getErrorMessage';
import Button from '../../components/Button';
import Loader from '../../components/Loader';
import ErrorMessage from '../../components/ErrorMessage';
import SuccessMessage from '../../components/SuccessMessage';
import StatusBadge from '../../components/StatusBadge';
import OrderInfo from '../orders/OrderInfo';
import PaymentList from '../payments/PaymentList';

// Staff: one order, with a form to change its status.
function AdminOrderDetailsPage() {
  const { id } = useParams();
  const { hasRole } = useAuth();
  const isAdmin = hasRole(...ADMIN_ROLES);

  const [order, setOrder] = useState<OrderDetails | null>(null);
  const [payments, setPayments] = useState<Payment[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');

  const [newStatus, setNewStatus] = useState('');
  const [note, setNote] = useState('');

  useEffect(() => {
    Promise.all([getOrder(Number(id)), getOrderPayments(Number(id))])
      .then(([orderData, paymentData]) => {
        setOrder(orderData);
        setPayments(paymentData);
      })
      .catch((err) => setError(getErrorMessage(err)))
      .finally(() => setLoading(false));
  }, [id]);

  async function reload() {
    const [orderData, paymentData] = await Promise.all([getOrder(Number(id)), getOrderPayments(Number(id))]);
    setOrder(orderData);
    setPayments(paymentData);
  }

  // Reconciliation: ask the gateway what really happened (useful if a webhook was lost).
  async function handleVerify(paymentId: number) {
    setError('');
    setMessage('');
    try {
      const payment = await verifyPayment(paymentId);
      await reload();
      setMessage(`Gateway check done. Payment is ${payment.status}.`);
    } catch (err) {
      setError(getErrorMessage(err));
    }
  }

  async function handleRefund(paymentId: number) {
    if (!window.confirm('Refund this payment to the customer?')) {
      return;
    }
    setError('');
    setMessage('');
    try {
      await refundPayment(paymentId);
      await reload();
      setMessage('Payment refunded.');
    } catch (err) {
      setError(getErrorMessage(err));
    }
  }

  async function handleChangeStatus(event: FormEvent) {
    event.preventDefault();
    setError('');
    setMessage('');

    if (newStatus === '') {
      setError('Please choose the new status.');
      return;
    }

    try {
      const updated = await changeOrderStatus(Number(id), newStatus, note);
      await reload(); // payments can change too (Cash on Delivery is paid when Delivered)
      setMessage(`Status changed to ${updated.status}.`);
      setNewStatus('');
      setNote('');
    } catch (err) {
      setError(getErrorMessage(err));
    }
  }

  if (loading) {
    return <Loader text="Loading order..." />;
  }

  if (!order) {
    return <ErrorMessage message={error || 'Order not found.'} />;
  }

  return (
    <div>
      <Link to="/admin/orders">← All orders</Link>

      <div className="page-header">
        <h1>Order {order.orderNumber}</h1>
        <StatusBadge status={order.status} />
      </div>
      <p className="hint">
        {order.customerName} ({order.customerEmail}) — placed on {formatDate(order.createdAt)}
      </p>

      {error && <ErrorMessage message={error} />}
      {message && <SuccessMessage message={message} />}

      {/* The backend tells us which statuses are allowed next. */}
      {order.allowedNextStatuses.length > 0 ? (
        <form className="card form-card status-form" onSubmit={handleChangeStatus}>
          <h3>Change status</h3>
          <select className="input" value={newStatus} onChange={(e) => setNewStatus(e.target.value)}>
            <option value="">-- choose --</option>
            {order.allowedNextStatuses.map((s) => (
              <option key={s} value={s}>{s}</option>
            ))}
          </select>
          <input className="input" placeholder="Note (optional)" value={note} onChange={(e) => setNote(e.target.value)} />
          <Button type="submit">Update</Button>
        </form>
      ) : (
        <p className="hint">This order is finished. Its status cannot change any more.</p>
      )}

      <OrderInfo order={order} />

      <h3>Payments</h3>
      <PaymentList
        payments={payments}
        renderActions={(p) => (
          <>
            {p.method === 'Online' && p.status === 'Pending' && (
              <button className="link-button" onClick={() => handleVerify(p.id)}>Check with gateway</button>
            )}
            {isAdmin && p.method === 'Online' && p.status === 'Succeeded'
              && (order.status === 'Cancelled' || order.status === 'Returned') && (
              <button className="link-button danger" onClick={() => handleRefund(p.id)}>Refund</button>
            )}
          </>
        )}
      />
    </div>
  );
}

export default AdminOrderDetailsPage;
