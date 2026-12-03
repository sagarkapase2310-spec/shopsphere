import type { ReactNode } from 'react';
import type { Payment } from '../../types/payment';
import { formatDate, formatPrice } from '../../utils/format';

interface PaymentListProps {
  payments: Payment[];
  // Optional: extra buttons for each payment (used on the admin page).
  renderActions?: (payment: Payment) => ReactNode;
}

// A small table with all payment tries of an order.
function PaymentList({ payments, renderActions }: PaymentListProps) {
  if (payments.length === 0) {
    return <p className="hint">No payments yet.</p>;
  }

  return (
    <table className="table">
      <thead>
        <tr>
          <th>Date</th>
          <th>Method</th>
          <th>Amount</th>
          <th>Status</th>
          <th>Details</th>
          {renderActions && <th></th>}
        </tr>
      </thead>
      <tbody>
        {payments.map((p) => (
          <tr key={p.id}>
            <td>{formatDate(p.createdAt)}</td>
            <td>{p.method === 'CashOnDelivery' ? 'Cash on Delivery' : 'Online'}</td>
            <td>{formatPrice(p.amount)}</td>
            <td>{p.status}</td>
            <td className="hint">
              {p.failureReason}
              {p.gatewayPaymentId && <div>Payment id: {p.gatewayPaymentId}</div>}
              {p.gatewayRefundId && <div>Refund id: {p.gatewayRefundId}</div>}
            </td>
            {renderActions && <td>{renderActions(p)}</td>}
          </tr>
        ))}
      </tbody>
    </table>
  );
}

export default PaymentList;
