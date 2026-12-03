import { useEffect, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { getProduct } from '../../api/productApi';
import { addToCart } from '../../api/cartApi';
import type { ProductDetails } from '../../types/catalog';
import { ROLES } from '../../types/auth';
import { useAuth } from '../auth/useAuth';
import { formatPrice, getImageUrl } from '../../utils/format';
import { getErrorMessage } from '../../utils/getErrorMessage';
import Button from '../../components/Button';
import Loader from '../../components/Loader';
import ErrorMessage from '../../components/ErrorMessage';
import SuccessMessage from '../../components/SuccessMessage';

// Customer page: /products/5
function ProductDetailsPage() {
  const { id } = useParams();
  const navigate = useNavigate();
  const { isLoggedIn, hasRole } = useAuth();

  const [product, setProduct] = useState<ProductDetails | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [selectedImage, setSelectedImage] = useState<string | null>(null);

  // Add to cart
  const [quantity, setQuantity] = useState(1);
  const [cartMessage, setCartMessage] = useState('');
  const [cartError, setCartError] = useState('');

  // Load the product when the page opens.
  useEffect(() => {
    getProduct(Number(id))
      .then((data) => {
        setProduct(data);
        if (data.images.length > 0) {
          setSelectedImage(data.images[0].imageUrl); // the main image comes first
        }
      })
      .catch((err) => setError(getErrorMessage(err)))
      .finally(() => setLoading(false));
  }, [id]);

  async function handleAddToCart() {
    setCartMessage('');
    setCartError('');

    // Must be logged in to use the cart.
    if (!isLoggedIn) {
      navigate('/login', { state: { from: `/products/${id}` } });
      return;
    }

    // Only customers have a cart (the backend checks this too).
    if (!hasRole(ROLES.Customer)) {
      setCartError('Only customer accounts can use the cart.');
      return;
    }

    try {
      await addToCart(Number(id), quantity);
      setCartMessage('Added to cart.');
    } catch (err) {
      setCartError(getErrorMessage(err));
    }
  }

  if (loading) {
    return <Loader text="Loading product..." />;
  }

  if (error || !product) {
    return (
      <div>
        <ErrorMessage message={error || 'Product not found.'} />
        <Link to="/">Back to products</Link>
      </div>
    );
  }

  const bigImageUrl = getImageUrl(selectedImage);
  const inStock = product.stockQuantity > 0;

  return (
    <div>
      <Link to="/">← Back to products</Link>

      <div className="product-details">
        <div className="gallery">
          {bigImageUrl ? (
            <img src={bigImageUrl} alt={product.name} className="gallery-main" />
          ) : (
            <div className="gallery-main no-image">No image</div>
          )}

          {product.images.length > 1 && (
            <div className="thumbnails">
              {product.images.map((image) => (
                <img key={image.id} src={getImageUrl(image.imageUrl) ?? ''} alt=""
                  className={image.imageUrl === selectedImage ? 'thumbnail selected' : 'thumbnail'}
                  onClick={() => setSelectedImage(image.imageUrl)} />
              ))}
            </div>
          )}
        </div>

        <div className="product-info">
          <span className="product-card-category">{product.categoryName}</span>
          <h1>{product.name}</h1>
          <p className="price big">{formatPrice(product.price)}</p>
          <p className="hint">SKU: {product.sku}</p>

          {inStock ? (
            <p className="in-stock">In stock ({product.stockQuantity} left)</p>
          ) : (
            <p className="out-of-stock">Out of stock</p>
          )}

          <p>{product.description}</p>

          {cartMessage && (
            <SuccessMessage message={cartMessage} />
          )}
          {cartError && <ErrorMessage message={cartError} />}

          {inStock && (
            <div className="add-to-cart">
              <label htmlFor="quantity">Quantity</label>
              <select id="quantity" className="input" value={quantity}
                onChange={(e) => setQuantity(Number(e.target.value))}>
                {[1, 2, 3, 4, 5, 6, 7, 8, 9, 10].map((n) => (
                  <option key={n} value={n}>{n}</option>
                ))}
              </select>
              <Button onClick={handleAddToCart}>Add to cart</Button>
            </div>
          )}

          {cartMessage && <Link to="/cart">Go to cart →</Link>}
        </div>
      </div>
    </div>
  );
}

export default ProductDetailsPage;
