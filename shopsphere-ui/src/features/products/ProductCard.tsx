import { Link } from 'react-router-dom';
import type { ProductListItem } from '../../types/catalog';
import { formatPrice, getImageUrl } from '../../utils/format';

// One product box in the product grid.
function ProductCard({ product }: { product: ProductListItem }) {
  const imageUrl = getImageUrl(product.mainImageUrl);

  return (
    <Link to={`/products/${product.id}`} className="product-card">
      {imageUrl ? (
        <img src={imageUrl} alt={product.name} className="product-card-image" />
      ) : (
        <div className="product-card-image no-image">No image</div>
      )}

      <div className="product-card-body">
        <span className="product-card-category">{product.categoryName}</span>
        <h3>{product.name}</h3>
        <strong className="price">{formatPrice(product.price)}</strong>
        {product.stockQuantity === 0 && <span className="out-of-stock"> Out of stock</span>}
      </div>
    </Link>
  );
}

export default ProductCard;
