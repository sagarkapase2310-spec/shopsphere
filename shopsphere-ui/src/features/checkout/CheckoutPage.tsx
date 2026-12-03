import { useEffect, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { getCart } from '../../api/cartApi';
import { deleteAddress, getMyAddresses } from '../../api/addressApi';
import { placeOrder } from '../../api/orderApi';
import type { Cart } from '../../types/cart';
import type { Address } from '../../types/order';
import { formatPrice } from '../../utils/format';
import { getErrorMessage } from '../../utils/getErrorMessage';
import Button from '../../components/Button';
import Loader from '../../components/Loader';
import ErrorMessage from '../../components/ErrorMessage';
import AddressForm from './AddressForm';

function CheckoutPage() {
  const navigate = useNavigate();

  const [cart, setCart] = useState<Cart | null>(null);
  const [addresses, setAddresses] = useState<Address[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  const [shippingId, setShippingId] = useState<number | null>(null);
  const [billingSame, setBillingSame] = useState(true);
  const [billingId, setBillingId] = useState<number | null>(null);
  const [showAddressForm, setShowAddressForm] = useState(false);
  const [placing, setPlacing] = useState(false);

  // One random key for this checkout. It stays the same if the user clicks "Place order" again.
  const [idempotencyKey] = useState(() => crypto.randomUUID());

  // Load the cart and the saved addresses when the page opens.
  useEffect(() => {
    Promise.all([getCart(), getMyAddresses()])
      .then(([cartData, addressData]) => {
        setCart(cartData);
        setAddresses(addressData);

        // Pick the default address (it comes first in the list).
        if (addressData.length > 0) {
          setShippingId(addressData[0].id);
        }
      })
      .catch((err) => setError(getErrorMessage(err)))
      .finally(() => setLoading(false));
  }, []);

  function handleAddressSaved(address: Address) {
    setAddresses([...addresses, address]);
    setShippingId(address.id); // select the new address
    setShowAddressForm(false);
  }

  async function handleDeleteAddress(id: number) {
    if (!window.confirm('Delete this address?')) {
      return;
    }
    try {
      await deleteAddress(id);
      setAddresses(addresses.filter((a) => a.id !== id));
      if (shippingId === id) setShippingId(null);
      if (billingId === id) setBillingId(null);
    } catch (err) {
      setError(getErrorMessage(err));
    }
  }

  async function handlePlaceOrder() {
    setError('');

    if (shippingId === null) {
      setError('Please choose a shipping address.');
      return;
    }

    if (!billingSame && billingId === null) {
      setError('Please choose a billing address.');
      return;
    }

    setPlacing(true);
    try {
      const order = await placeOrder(shippingId, billingSame ? null : billingId, idempotencyKey);
      // Go to the order page and show the "Thank you" message there.
      navigate(`/orders/${order.id}`, { replace: true, state: { justPlaced: true } });
    } catch (err) {
      setError(getErrorMessage(err));
      setPlacing(false);
    }
  }

  if (loading) {
    return <Loader text="Loading checkout..." />;
  }

  if (!cart || cart.items.length === 0) {
    return (
      <div>
        <h1>Checkout</h1>
        {error && <ErrorMessage message={error} />}
        <p>Your cart is empty.</p>
        <Link to="/">Continue shopping</Link>
      </div>
    );
  }

  return (
    <div>
      <h1>Checkout</h1>

      {error && <ErrorMessage message={error} />}

      {cart.hasProblems && (
        <ErrorMessage message="Some items in your cart are not available. Please fix your cart first." />
      )}

      <div className="cart-layout">
        <div className="cart-items">
          {/* ----- Shipping address ----- */}
          <h3>1. Shipping address</h3>

          {addresses.length === 0 && <p>You have no saved address. Please add one.</p>}

          {addresses.map((address) => (
            <label key={address.id} className="address-option">
              <input type="radio" name="shipping" checked={shippingId === address.id}
                onChange={() => setShippingId(address.id)} />
              <span>
                <strong>{address.fullName}</strong> ({address.phone})<br />
                {address.line1}{address.line2 ? `, ${address.line2}` : ''}, {address.city}, {address.state} - {address.postalCode}
              </span>
              <button type="button" className="link-button danger" onClick={() => handleDeleteAddress(address.id)}>Delete</button>
            </label>
          ))}

          {showAddressForm ? (
            <AddressForm onSaved={handleAddressSaved} onCancel={() => setShowAddressForm(false)} />
          ) : (
            <Button variant="secondary" onClick={() => setShowAddressForm(true)}>+ Add new address</Button>
          )}

          {/* ----- Billing address ----- */}
          <h3>2. Billing address</h3>

          <label className="checkbox">
            <input type="checkbox" checked={billingSame} onChange={(e) => setBillingSame(e.target.checked)} />
            Same as shipping address
          </label>

          {!billingSame && addresses.map((address) => (
            <label key={address.id} className="address-option">
              <input type="radio" name="billing" checked={billingId === address.id}
                onChange={() => setBillingId(address.id)} />
              <span><strong>{address.fullName}</strong> - {address.line1}, {address.city}</span>
            </label>
          ))}

          {/* ----- Items ----- */}
          <h3>3. Items</h3>
          <table className="table">
            <tbody>
              {cart.items.map((item) => (
                <tr key={item.itemId}>
                  <td>{item.productName}</td>
                  <td>{item.quantity} × {formatPrice(item.unitPrice)}</td>
                  <td>{formatPrice(item.lineTotal)}</td>
                </tr>
              ))}
            </tbody>
          </table>
          <Link to="/cart">Change cart</Link>
        </div>

        {/* ----- Totals ----- */}
        <div className="card cart-summary">
          <h3>Order summary</h3>
          <div className="summary-row"><span>Items ({cart.totalQuantity})</span><span>{formatPrice(cart.subtotal)}</span></div>
          <div className="summary-row"><span>Discount</span><span>- {formatPrice(cart.discount)}</span></div>
          <div className="summary-row"><span>Shipping</span><span>{cart.shippingFee === 0 ? 'Free' : formatPrice(cart.shippingFee)}</span></div>
          <div className="summary-row summary-total"><span>Total</span><span>{formatPrice(cart.total)}</span></div>

          <p className="hint">After you place the order, you choose: pay online or Cash on Delivery.</p>

          <Button onClick={handlePlaceOrder} disabled={placing || cart.hasProblems}>
            {placing ? 'Placing order...' : 'Place order'}
          </Button>
        </div>
      </div>
    </div>
  );
}

export default CheckoutPage;
