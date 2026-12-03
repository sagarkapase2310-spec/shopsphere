import { useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { useSearchParams } from 'react-router-dom';
import { getProducts } from '../../api/productApi';
import { getCategories } from '../../api/categoryApi';
import type { Category, PagedResult, ProductListItem } from '../../types/catalog';
import { flattenCategories } from '../../utils/format';
import { getErrorMessage } from '../../utils/getErrorMessage';
import ProductCard from './ProductCard';
import Button from '../../components/Button';
import Loader from '../../components/Loader';
import ErrorMessage from '../../components/ErrorMessage';
import Pagination from '../../components/Pagination';

// Customer product list: search, filter by category and price, sort, pages.
// All filters are kept in the URL (?search=...&page=2), so the Back button and page reload work.
function ProductListPage() {
  const [searchParams, setSearchParams] = useSearchParams();
  const queryString = searchParams.toString();

  const [result, setResult] = useState<PagedResult<ProductListItem> | null>(null);
  const [loadedQuery, setLoadedQuery] = useState<string | null>(null);
  const [error, setError] = useState('');
  const [categories, setCategories] = useState<Category[]>([]);

  // Text boxes: the user types, and we apply the values when they press "Apply".
  const [searchText, setSearchText] = useState(searchParams.get('search') ?? '');
  const [minPrice, setMinPrice] = useState(searchParams.get('minPrice') ?? '');
  const [maxPrice, setMaxPrice] = useState(searchParams.get('maxPrice') ?? '');

  // Load categories once.
  useEffect(() => {
    getCategories()
      .then((data) => setCategories(data))
      .catch((err) => setError(getErrorMessage(err)));
  }, []);

  // Load products every time the URL filters change.
  useEffect(() => {
    let cancelled = false; // ignore old answers if the user changed filters quickly

    getProducts(queryString)
      .then((data) => {
        if (!cancelled) {
          setResult(data);
          setError('');
          setLoadedQuery(queryString);
        }
      })
      .catch((err) => {
        if (!cancelled) {
          setError(getErrorMessage(err));
          setLoadedQuery(queryString);
        }
      });

    return () => {
      cancelled = true;
    };
  }, [queryString]);

  const isLoading = loadedQuery !== queryString;

  // Change some values in the URL. Any filter change goes back to page 1.
  function updateFilters(changes: Record<string, string>) {
    const newParams = new URLSearchParams(searchParams);

    for (const [key, value] of Object.entries(changes)) {
      if (value === '') {
        newParams.delete(key);
      } else {
        newParams.set(key, value);
      }
    }

    if (!('page' in changes)) {
      newParams.delete('page');
    }

    setSearchParams(newParams);
  }

  function handleApply(event: FormEvent) {
    event.preventDefault();
    updateFilters({ search: searchText.trim(), minPrice, maxPrice });
  }

  function handleClear() {
    setSearchText('');
    setMinPrice('');
    setMaxPrice('');
    setSearchParams(new URLSearchParams());
  }

  return (
    <div>
      <h1>Products</h1>

      <form className="filters" onSubmit={handleApply}>
        <input className="input" placeholder="Search by name or SKU" value={searchText}
          onChange={(e) => setSearchText(e.target.value)} />

        <select className="input" value={searchParams.get('categoryId') ?? ''}
          onChange={(e) => updateFilters({ categoryId: e.target.value })}>
          <option value="">All categories</option>
          {flattenCategories(categories).map((c) => (
            <option key={c.id} value={c.id}>{c.label}</option>
          ))}
        </select>

        <input className="input price-input" type="number" min="0" placeholder="Min ₹" value={minPrice}
          onChange={(e) => setMinPrice(e.target.value)} />
        <input className="input price-input" type="number" min="0" placeholder="Max ₹" value={maxPrice}
          onChange={(e) => setMaxPrice(e.target.value)} />

        <select className="input" value={searchParams.get('sortBy') ?? 'newest'}
          onChange={(e) => updateFilters({ sortBy: e.target.value === 'newest' ? '' : e.target.value })}>
          <option value="newest">Newest</option>
          <option value="price_asc">Price: low to high</option>
          <option value="price_desc">Price: high to low</option>
          <option value="name_asc">Name: A to Z</option>
        </select>

        <Button type="submit">Apply</Button>
        <Button type="button" variant="secondary" onClick={handleClear}>Clear</Button>
      </form>

      {error && <ErrorMessage message={error} />}

      {isLoading && <Loader text="Loading products..." />}

      {!isLoading && result && (
        <>
          <p className="hint">{result.totalCount} product(s) found</p>

          {result.items.length === 0 ? (
            <p>No products match your filters.</p>
          ) : (
            <div className="product-grid">
              {result.items.map((product) => (
                <ProductCard key={product.id} product={product} />
              ))}
            </div>
          )}

          <Pagination page={result.page} totalPages={result.totalPages}
            onPageChange={(page) => updateFilters({ page: String(page) })} />
        </>
      )}
    </div>
  );
}

export default ProductListPage;
