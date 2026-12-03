import { useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { deleteProduct, getProductsForAdmin } from '../../api/productApi';
import type { PagedResult, ProductListItem } from '../../types/catalog';
import { formatPrice } from '../../utils/format';
import { getErrorMessage } from '../../utils/getErrorMessage';
import Button from '../../components/Button';
import Loader from '../../components/Loader';
import ErrorMessage from '../../components/ErrorMessage';
import Pagination from '../../components/Pagination';

// Admin: list of ALL products (also inactive), with edit and delete.
function AdminProductsPage() {
  const [result, setResult] = useState<PagedResult<ProductListItem> | null>(null);
  const [error, setError] = useState('');

  const [searchInput, setSearchInput] = useState('');
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const [reloadCounter, setReloadCounter] = useState(0); // change it to load the list again

  useEffect(() => {
    const queryString = new URLSearchParams({ search, page: String(page), pageSize: '10' }).toString();

    getProductsForAdmin(queryString)
      .then((data) => {
        setResult(data);
        setError('');
      })
      .catch((err) => setError(getErrorMessage(err)));
  }, [search, page, reloadCounter]);

  function handleSearch(event: FormEvent) {
    event.preventDefault();
    setSearch(searchInput.trim());
    setPage(1);
  }

  async function handleDelete(product: ProductListItem) {
    if (!window.confirm(`Delete "${product.name}"? Customers will not see it any more.`)) {
      return;
    }

    try {
      await deleteProduct(product.id);
      setReloadCounter(reloadCounter + 1);
    } catch (err) {
      setError(getErrorMessage(err));
    }
  }

  return (
    <div>
      <div className="page-header">
        <h1>Products</h1>
        <Link to="/admin/products/new"><Button>+ Add product</Button></Link>
      </div>

      <form className="filters" onSubmit={handleSearch}>
        <input className="input" placeholder="Search by name or SKU" value={searchInput}
          onChange={(e) => setSearchInput(e.target.value)} />
        <Button type="submit">Search</Button>
      </form>

      {error && <ErrorMessage message={error} />}

      {!result ? (
        <Loader text="Loading products..." />
      ) : (
        <>
          <table className="table">
            <thead>
              <tr>
                <th>Id</th>
                <th>Name</th>
                <th>SKU</th>
                <th>Category</th>
                <th>Price</th>
                <th>Stock</th>
                <th>Status</th>
                <th>Actions</th>
              </tr>
            </thead>
            <tbody>
              {result.items.map((p) => (
                <tr key={p.id}>
                  <td>{p.id}</td>
                  <td>{p.name}</td>
                  <td>{p.sku}</td>
                  <td>{p.categoryName}</td>
                  <td>{formatPrice(p.price)}</td>
                  <td>{p.stockQuantity}</td>
                  <td>
                    <span className={p.isActive ? 'badge badge-green' : 'badge badge-gray'}>
                      {p.isActive ? 'Active' : 'Inactive'}
                    </span>
                  </td>
                  <td className="actions">
                    <Link to={`/admin/products/${p.id}/edit`}>Edit</Link>
                    <button className="link-button danger" onClick={() => handleDelete(p)}>Delete</button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>

          {result.items.length === 0 && <p>No products found.</p>}

          <Pagination page={result.page} totalPages={result.totalPages} onPageChange={setPage} />
        </>
      )}
    </div>
  );
}

export default AdminProductsPage;
