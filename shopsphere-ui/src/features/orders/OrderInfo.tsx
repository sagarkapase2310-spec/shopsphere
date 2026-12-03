import { Link } from 'react-router-dom';
import type { OrderDetails } from '../../types/order';
import { formatDate, formatPrice } from '../../utils/format';

// Shows the order details. Used by both the customer page and the admin page.
function OrderInfo({ order }: { order: OrderDetails }) {
  return (
    <div className="cart-layout">
      <div className="cart-items">
        {/* ----- Items (prices at the time of purchase) ----- */}
        <h3>Items</h3>
        <table className="table">
          <thead>
            <tr>
              <th>Product</th>
              <th>SKU</th>
              <th>Price</th>
              <th>Qty</th>
              <th>Total</th>
            </tr>
          </thead>
          <tbody>
            {order.items.map((item) => (
              <tr key={item.sku}>
                <td><Link to={`/products/${item.productId}`}>{item.productName}</Link></td>
                <td>{item.sku}</td>
                <td>{formatPrice(item.unitPrice)}</td>
                <td>{item.quantity}</td>
                <td>{formatPrice(item.lineTotal)}</td>
              </tr>
            ))}
          </tbody>
        </table>

        {/* ----- Addresses ----- */}
        <div className="address-boxes">
          <div className="card">
            <h4>Shipping to</h4>
            <p><strong>{order.shippingName}</strong> ({order.shippingPhone})<br />{order.shippingAddress}</p>
          </div>
          <div className="card">
            <h4>Billing</h4>
            <p><strong>{order.billingName}</strong> ({order.billingPhone})<br />{order.billingAddress}</p>
          </div>
        </div>

        {/* ----- Tracking ----- */}
        <h3>Order tracking</h3>
        <ul className="timeline">
          {order.history.map((h, index) => (
            <li key={index}>
              <strong>{h.status}</strong> — {formatDate(h.changedAt)}
              {h.note && <div className="hint">{h.note}</div>}
            </li>
          ))}
        </ul>
      </div>

      {/* ----- Totals ----- */}
      <div className="card cart-summary">
        <h3>Payment summary</h3>
        <div className="summary-row"><span>Subtotal</span><span>{formatPrice(order.subtotal)}</span></div>
        <div className="summary-row"><span>Discount</span><span>- {formatPrice(order.discount)}</span></div>
        <div className="summary-row"><span>Shipping</span><span>{order.shippingFee === 0 ? 'Free' : formatPrice(order.shippingFee)}</span></div>
        <div className="summary-row summary-total"><span>Total</span><span>{formatPrice(order.total)}</span></div>
      </div>
    </div>
  );
}

export default OrderInfo;
