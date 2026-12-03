import { useEffect, useState } from 'react';
import type { ChangeEvent, FormEvent } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import {
  createProduct,
  deleteProductImage,
  getProductForAdmin,
  setMainProductImage,
  updateProduct,
  uploadProductImage,
} from '../../api/productApi';
import { getAllCategoriesForAdmin } from '../../api/categoryApi';
import type { Category, ProductImage } from '../../types/catalog';
import { flattenCategories, getImageUrl } from '../../utils/format';
import { getErrorMessage } from '../../utils/getErrorMessage';
import Button from '../../components/Button';
import Input from '../../components/Input';
import Loader from '../../components/Loader';
import ErrorMessage from '../../components/ErrorMessage';
import SuccessMessage from '../../components/SuccessMessage';

// The values of the form. Price is text here because it comes from a text box.
interface ProductForm {
  name: string;
  sku: string;
  price: string;
  stockQuantity: string;
  categoryId: string;
  description: string;
  isActive: boolean;
}

const emptyForm: ProductForm = {
  name: '',
  sku: '',
  price: '',
  stockQuantity: '0',
  categoryId: '',
  description: '',
  isActive: true,
};

// One page for both "Add product" (/admin/products/new) and "Edit product" (/admin/products/5/edit).
function AdminProductFormPage() {
  const { id } = useParams();
  const isEditMode = id !== undefined;
  const productId = Number(id);
  const navigate = useNavigate();

  const [form, setForm] = useState<ProductForm>(emptyForm);
  const [images, setImages] = useState<ProductImage[]>([]);
  const [categories, setCategories] = useState<Category[]>([]);
  const [loading, setLoading] = useState(isEditMode);
  const [saving, setSaving] = useState(false);
  const [uploading, setUploading] = useState(false);
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');

  // The "version" of the product we loaded. Sent back on save, so the backend can see
  // if someone else changed the product in the meantime (optimistic concurrency).
  const [rowVersion, setRowVersion] = useState('');

  // Load categories for the dropdown.
  useEffect(() => {
    getAllCategoriesForAdmin()
      .then((data) => setCategories(data))
      .catch((err) => setError(getErrorMessage(err)));
  }, []);

  // Edit mode: load the product and fill the form.
  useEffect(() => {
    if (!isEditMode) {
      return;
    }

    getProductForAdmin(productId)
      .then((product) => {
        setForm({
          name: product.name,
          sku: product.sku,
          price: String(product.price),
          stockQuantity: String(product.stockQuantity),
          categoryId: String(product.categoryId),
          description: product.description ?? '',
          isActive: product.isActive,
        });
        setImages(product.images);
        setRowVersion(product.rowVersion);
      })
      .catch((err) => setError(getErrorMessage(err)))
      .finally(() => setLoading(false));
  }, [isEditMode, productId]);

  // One change handler for all inputs: uses the "name" of the input.
  function handleChange(event: ChangeEvent<HTMLInputElement | HTMLTextAreaElement | HTMLSelectElement>) {
    const { name, value } = event.target;
    setForm({ ...form, [name]: value });
  }

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    setError('');
    setMessage('');
    setSaving(true);

    const request = {
      name: form.name,
      sku: form.sku.toUpperCase(),
      price: Number(form.price),
      stockQuantity: Number(form.stockQuantity),
      categoryId: Number(form.categoryId),
      description: form.description === '' ? null : form.description,
      isActive: form.isActive,
      rowVersion: rowVersion,
    };

    try {
      if (isEditMode) {
        const updated = await updateProduct(productId, request);
        setImages(updated.images);
        setRowVersion(updated.rowVersion); // new version after our save
        setMessage('Product saved.');
      } else {
        const created = await createProduct(request);
        // Go to the edit page, where images can be added.
        navigate(`/admin/products/${created.id}/edit`, { replace: true });
      }
    } catch (err) {
      setError(getErrorMessage(err));
    } finally {
      setSaving(false);
    }
  }

  async function handleImageUpload(event: ChangeEvent<HTMLInputElement>) {
    const file = event.target.files?.[0];
    if (!file) {
      return;
    }

    setError('');
    setUploading(true);
    try {
      const updated = await uploadProductImage(productId, file);
      setImages(updated.images);
    } catch (err) {
      setError(getErrorMessage(err));
    } finally {
      setUploading(false);
      event.target.value = ''; // so the same file can be chosen again
    }
  }

  async function handleSetMain(imageId: number) {
    try {
      const updated = await setMainProductImage(productId, imageId);
      setImages(updated.images);
    } catch (err) {
      setError(getErrorMessage(err));
    }
  }

  async function handleDeleteImage(imageId: number) {
    if (!window.confirm('Delete this image?')) {
      return;
    }
    try {
      const updated = await deleteProductImage(productId, imageId);
      setImages(updated.images);
    } catch (err) {
      setError(getErrorMessage(err));
    }
  }

  if (loading) {
    return <Loader text="Loading product..." />;
  }

  return (
    <div>
      <Link to="/admin/products">← Back to products</Link>
      <h1>{isEditMode ? 'Edit product' : 'Add product'}</h1>

      {error && <ErrorMessage message={error} />}
      {message && <SuccessMessage message={message} />}

      <div className="card form-card">
        <form onSubmit={handleSubmit}>
          <Input label="Name" name="name" value={form.name} onChange={handleChange} required />

          <Input label="SKU (capital letters, numbers, '-')" name="sku" value={form.sku}
            onChange={handleChange} placeholder="MOB-SAM-001" required />

          <Input label="Price (₹)" name="price" type="number" step="0.01" min="0"
            value={form.price} onChange={handleChange} required />

          {/* Stock is set here only for a NEW product. After that, use Inventory -> Adjust (so every change is recorded). */}
          {isEditMode ? (
            <p>
              Stock: <strong>{form.stockQuantity}</strong>{' '}
              <Link to={`/admin/inventory/${productId}`}>(change it on the Inventory page)</Link>
            </p>
          ) : (
            <Input label="First stock quantity" name="stockQuantity" type="number" min="0" step="1"
              value={form.stockQuantity} onChange={handleChange} required />
          )}

          <div className="form-field">
            <label htmlFor="categoryId">Category</label>
            <select id="categoryId" name="categoryId" className="input" value={form.categoryId}
              onChange={handleChange} required>
              <option value="">-- choose --</option>
              {flattenCategories(categories).map((c) => (
                <option key={c.id} value={c.id}>{c.label}</option>
              ))}
            </select>
          </div>

          <div className="form-field">
            <label htmlFor="description">Description</label>
            <textarea id="description" name="description" className="input" rows={4}
              value={form.description} onChange={handleChange} />
          </div>

          <label className="checkbox">
            <input type="checkbox" checked={form.isActive}
              onChange={(e) => setForm({ ...form, isActive: e.target.checked })} />
            Active (customers can see it)
          </label>

          <Button type="submit" disabled={saving}>{saving ? 'Saving...' : 'Save'}</Button>
        </form>
      </div>

      {/* Images can be added only after the product is created (we need its id). */}
      {isEditMode ? (
        <div className="card form-card">
          <h3>Images</h3>
          <p className="hint">.jpg, .png or .webp, max 2 MB. The main image is shown in the product list.</p>

          <input type="file" accept=".jpg,.jpeg,.png,.webp" onChange={handleImageUpload} disabled={uploading} />
          {uploading && <Loader text="Uploading..." />}

          <div className="image-list">
            {images.map((image) => (
              <div key={image.id} className="image-item">
                <img src={getImageUrl(image.imageUrl) ?? ''} alt="" />
                {image.isMain ? (
                  <span className="badge badge-green">Main</span>
                ) : (
                  <button className="link-button" onClick={() => handleSetMain(image.id)}>Set main</button>
                )}
                <button className="link-button danger" onClick={() => handleDeleteImage(image.id)}>Delete</button>
              </div>
            ))}
          </div>
        </div>
      ) : (
        <p className="hint">Save the product first, then you can add images.</p>
      )}
    </div>
  );
}

export default AdminProductFormPage;
