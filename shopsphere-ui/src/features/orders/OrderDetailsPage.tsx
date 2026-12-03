import { useEffect, useState } from 'react';
import { Link, useLocation, useNavigate, useParams } from 'react-router-dom';
import { cancelOrder, getOrder } from '../../api/orderApi';
import { getOrderPayments, initiatePayment } from '../../api/paymentApi';
import type { OrderDetails } from '../../types/order';
import type { Payment } from '../../types/payment';
import { formatDate } from '../../utils/format';
import { getErrorMessage } from '../../utils/getErrorMessage';
import Button from '../../components/Button';
import Loader from '../../components/Loader';
import ErrorMessage from '../../components/ErrorMessage';
import SuccessMessage from '../../components/SuccessMessage';
import StatusBadge from '../../components/StatusBadge';
import PaymentList from '../payments/PaymentList';
import OrderInfo from './OrderInfo';

// Customer: one order (/orders/5). Also the "Thank you" page after checkout, and the page after payment.
function OrderDetailsPage() {
  const { id } = useParams();
  const location = useLocation();
  const navigate = useNavigate();

  const pageState = location.state as { justPlaced?: boolean; paymentFinished?: boolean } | null;

  const [order, setOrder] = useState<OrderDetails | null>(null);
  const [payments, setPayments] = useState<Payment[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');
  const [working, setWorking] = useState(false);

  // Load the order and its payments.
  useEffect(() => {
    Promise.all([getOrder(Number(id)), getOrderPayments(Number(id))])
      .then(([orderData, paymentData]) => {
        setOrder(orderData);
        setPayments(paymentData);
      })
      .catch((err) => setError(getErrorMessage(err)))
      .finally(() => setLoading(false));
  }, [id]);

  // MICROSERVICES: some changes happen a moment LATER, in another service:
  //  - the Catalog service reserves the stock after the order is placed (stockStatus "Waiting" -> "Reserved"),
  //  - the Order service confirms the order after the Payment service says "paid" (an event through RabbitMQ).
  // While we wait for one of these, we ask the backend again every second.
  useEffect(() => {
    if (!order) {
      return;
    }

    const paidOrCod = payments.some(
      (p) => p.status === 'Succeeded' || (p.method === 'CashOnDelivery' && p.status === 'Pending'),
    );
    const waiting = order.stockStatus === 'Waiting' || (order.status === 'Pending' && paidOrCod);
    if (!waiting) {
      return;
    }

    const timer = setTimeout(() => {
      Promise.all([getOrder(Number(id)), getOrderPayments(Number(id))])
        .then(([orderData, paymentData]) => {
          setOrder(orderData);
          setPayments(paymentData);
        })
        .catch((err) => setError(getErrorMessage(err)));
    }, 1000);

    return () => clearTimeout(timer);
  }, [order, payments, id]);

  async function reload() {
    const [orderData, paymentData] = await Promise.all([getOrder(Number(id)), getOrderPayments(Number(id))]);
    setOrder(orderData);
    setPayments(paymentData);
  }

  async function handleCashOnDelivery() {
    setError('');
    setWorking(true);
    try {
      await initiatePayment(Number(id), 'CashOnDelivery');
      await reload();
      setMessage('Cash on Delivery selected. Your order will be confirmed in a moment.');
    } catch (err) {
      setError(getErrorMessage(err));
    } finally {
      setWorking(false);
    }
  }

  async function handlePayOnline() {
    setError('');
    setWorking(true);
    try {
      const payment = await initiatePayment(Number(id), 'Online');
      // Go to the (test) gateway page.
      navigate(`/payment/test-gateway?gatewayOrderId=${payment.gatewayOrderId}&orderId=${id}&amount=${payment.amount}`);
    } catch (err) {
      setError(getErrorMessage(err));
      setWorking(false);
    }
  }

  async function handleCancel() {
    const reason = window.prompt('Why do you want to cancel? (optional)');
    if (reason === null) {
      return; // user pressed "Cancel" in the prompt box
    }

    setError('');
    try {
      await cancelOrder(Number(id), reason);
      await reload();
      setMessage('Your order has been cancelled.');
    } catch (err) {
      setError(getErrorMessage(err));
    }
  }

  if (loading) {
    return <Loader text="Loading order..." />;
  }

  if (!order) {
    return (
      <div>
        <ErrorMessage message={error || 'Order not found.'} />
        <Link to="/orders">Back to my orders</Link>
      </div>
    );
  }

  const lastPayment = payments.length > 0 ? payments[payments.length - 1] : null;
  const hasPaidOnline = payments.some((p) => p.method === 'Online' && p.status === 'Succeeded');
  const hasOpenPayment = payments.some(
    (p) => p.status === 'Succeeded' || (p.method === 'CashOnDelivery' && p.status === 'Pending'),
  );

  // Stock is still being checked by the Catalog service.
  const checkingStock = order.stockStatus === 'Waiting';
  // Paid (or COD chosen), the Order service will confirm it in a moment.
  const confirming = order.status === 'Pending' && hasOpenPayment;
  // The order can be paid only while it is Pending AND the stock is reserved.
  const needsPayment = order.status === 'Pending' && order.stockStatus === 'Reserved' && !hasOpenPayment;

  return (
    <div>
      <Link to="/orders">← My orders</Link>

      {pageState?.justPlaced && !message && order.status === 'Pending' && !hasOpenPayment && (
        <SuccessMessage message={`Thank you! Your order ${order.orderNumber} has been placed.`} />
      )}

      {order.stockStatus === 'Failed' && (
        <ErrorMessage message="Sorry, some items were out of stock, so this order was cancelled. You were not charged." />
      )}

      {/* Result after coming back from the payment page. It is read from the backend, not from the bank page. */}
      {pageState?.paymentFinished && !message && lastPayment?.status === 'Succeeded' && (
        <SuccessMessage message="Payment received. Your order is confirmed!" />
      )}
      {pageState?.paymentFinished && !message && lastPayment?.status === 'Failed' && (
        <ErrorMessage message="Payment failed. You can try again or choose Cash on Delivery." />
      )}

      {message && <SuccessMessage message={message} />}
      {error && <ErrorMessage message={error} />}

      <div className="page-header">
        <h1>Order {order.orderNumber}</h1>
        <StatusBadge status={order.status} />
      </div>
      <p className="hint">Placed on {formatDate(order.createdAt)}</p>

      {checkingStock && (
        <div className="card form-card">
          <h3>Checking stock...</h3>
          <p className="hint">We are reserving your items. This takes a second.</p>
        </div>
      )}

      {confirming && (
        <div className="card form-card">
          <h3>Confirming your order...</h3>
          <p className="hint">Payment choice received. Your order will be confirmed in a moment.</p>
        </div>
      )}

      {/* ----- Payment choice ----- */}
      {needsPayment && (
        <div className="card form-card">
          <h3>Payment</h3>
          <p>Choose how you want to pay:</p>
          <div className="button-row">
            <Button onClick={handlePayOnline} disabled={working}>💳 Pay online</Button>
            <Button variant="secondary" onClick={handleCashOnDelivery} disabled={working}>💵 Cash on Delivery</Button>
          </div>
        </div>
      )}

      {order.canCancel && (
        <Button variant="secondary" onClick={handleCancel}>Cancel order</Button>
      )}

      {order.status === 'Cancelled' && hasPaidOnline && (
        <p className="hint">You paid online for this order. The refund will be done by our team.</p>
      )}

      <OrderInfo order={order} />

      <h3>Payments</h3>
      <PaymentList payments={payments} />
    </div>
  );
}

export default OrderDetailsPage;
