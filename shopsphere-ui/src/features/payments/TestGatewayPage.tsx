import { useState } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import { completeTestPayment } from '../../api/paymentApi';
import { formatPrice } from '../../utils/format';
import { getErrorMessage } from '../../utils/getErrorMessage';
import Button from '../../components/Button';
import ErrorMessage from '../../components/ErrorMessage';

// A pretend bank page. In a real app this would be the Razorpay / Stripe page.
// URL: /payment/test-gateway?gatewayOrderId=...&orderId=5&amount=648
//
// Important: this page does NOT mark the order as paid.
// It only tells the test gateway "paid" or "failed". The gateway then sends a SIGNED webhook
// to our backend, and only the backend confirms the order.
function TestGatewayPage() {
  const [searchParams] = useSearchParams();
  const navigate = useNavigate();

  const gatewayOrderId = searchParams.get('gatewayOrderId') ?? '';
  const orderId = searchParams.get('orderId') ?? '';
  const amount = Number(searchParams.get('amount') ?? 0);

  const [error, setError] = useState('');
  const [working, setWorking] = useState(false);

  async function finish(success: boolean) {
    setError('');
    setWorking(true);
    try {
      await completeTestPayment(gatewayOrderId, success);
      // Back to the order page. It will read the real result from the backend.
      navigate(`/orders/${orderId}`, { replace: true, state: { paymentFinished: true } });
    } catch (err) {
      setError(getErrorMessage(err));
      setWorking(false);
    }
  }

  return (
    <div className="card test-bank">
      <h2>🏦 ShopSphere Test Bank</h2>
      <p className="hint">This is a test payment page. No real money and no card details are used.</p>

      <p>Payment reference: <strong>{gatewayOrderId}</strong></p>
      <p className="price big">{formatPrice(amount)}</p>

      {error && <ErrorMessage message={error} />}

      <div className="button-row">
        <Button onClick={() => finish(true)} disabled={working}>✅ Pay now</Button>
        <Button variant="secondary" onClick={() => finish(false)} disabled={working}>❌ Make payment fail</Button>
      </div>
    </div>
  );
}

export default TestGatewayPage;
