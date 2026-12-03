import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { clearCart, getCart, removeCartItem, updateCartItem } from '../../api/cartApi';
import type { Cart } from '../../types/cart';
import { formatPrice, getImageUrl } from '../../utils/format';
import { getErrorMessage } from '../../utils/getErrorMessage';
import Button from '../../components/Button';
import Loader from '../../components/Loader';
import ErrorMessage from '../../components/ErrorMessage';

// The customer's cart. All numbers (totals, discount, shipping) come from the backend.
function CartPage() {
  const [cart, setCart] = useState<Cart | null>(null);
  const [error, setError] = useState('');

  // Load the cart when the page opens.
  useEffect(() => {
    getCart()
      .then((data) => setCart(data))
      .catch((err) => setError(getErrorMessage(err)));
  }, []);

  async function changeQuantity(itemId: number, newQuantity: number) {
    if (newQuantity < 1) {
      return;
    }

    setError('');
    try {
      const updatedCart = await updateCartItem(itemId, newQuantity);
      setCart(updatedCart);
    } catch (err) {
      setError(getErrorMessage(err));
    }
  }

  async function removeItem(itemId: number) {
    setError('');
    try {
      const updatedCart = await removeCartItem(itemId);
      setCart(updatedCart);
    } catch (err) {
      setError(getErrorMessage(err));
    }
  }

  async function emptyCart() {
    if (!window.confirm('Remove all items from your cart?')) {
      return;
    }

    setError('');
    try {
      const updatedCart = await clearCart();
      setCart(updatedCart);
    } catch (err) {
      setError(getErrorMessage(err));
    }
  }

  if (!cart) {
    return error ? <ErrorMessage message={error} /> : <Loader text="Loading cart..." />;
  }

  if (cart.items.length === 0) {
    return (
      <div>
        <h1>My cart</h1>
        <p>Your cart is empty.</p>
        <Link to="/">Continue shopping</Link>
      </div>
    );
  }

  return (
    <div>
      <h1>My cart</h1>

      {error && <ErrorMessage message={error} />}

      {cart.hasProblems && (
        <ErrorMessage message="Some items have a problem (see below). They are not counted in the total." />
      )}

      <div className="cart-layout">
        {/* ----- Items ----- */}
        <div className="cart-items">
          {cart.items.map((item) => (
            <div key={item.itemId} className={item.isAvailable ? 'cart-item' : 'cart-item unavailable'}>
              {item.imageUrl ? (
                <img src={getImageUrl(item.imageUrl) ?? ''} alt={item.productName} className="cart-item-image" />
              ) : (
                <div className="cart-item-image no-image">No image</div>
              )}

              <div className="cart-item-info">
                <Link to={`/products/${item.productId}`}><strong>{item.productName}</strong></Link>
                <span className="hint">SKU: {item.sku}</span>
                <span>{formatPrice(item.unitPrice)} each</span>
                {item.message && <span className="field-error">{item.message}</span>}
              </div>

              <div className="quantity-box">
                <button onClick={() => changeQuantity(item.itemId, item.quantity - 1)}
                  disabled={item.quantity <= 1}>-</button>
                <span>{item.quantity}</span>
                <button onClick={() => changeQuantity(item.itemId, item.quantity + 1)}>+</button>
              </div>

              <strong className="cart-line-total">{formatPrice(item.lineTotal)}</strong>

              <button className="link-button danger" onClick={() => removeItem(item.itemId)}>Remove</button>
            </div>
          ))}

          <Button variant="secondary" onClick={emptyCart}>Empty cart</Button>
        </div>

        {/* ----- Totals ----- */}
        <div className="card cart-summary">
          <h3>Order summary</h3>

          <div className="summary-row">
            <span>Items ({cart.totalQuantity})</span>
            <span>{formatPrice(cart.subtotal)}</span>
          </div>

          <div className="summary-row">
            <span>Discount</span>
            <span>- {formatPrice(cart.discount)}</span>
          </div>

          <div className="summary-row">
            <span>Shipping</span>
            <span>{cart.shippingFee === 0 ? 'Free' : formatPrice(cart.shippingFee)}</span>
          </div>

          <div className="summary-row summary-total">
            <span>Total</span>
            <span>{formatPrice(cart.total)}</span>
          </div>

          <p className="hint">Free shipping on orders of ₹999 or more. 5% off on orders of ₹10,000 or more.</p>

          {cart.hasProblems ? (
            <Button disabled>Fix the items above to checkout</Button>
          ) : (
            <Link to="/checkout"><Button>Checkout</Button></Link>
          )}
        </div>
      </div>
    </div>
  );
}

export default CartPage;
