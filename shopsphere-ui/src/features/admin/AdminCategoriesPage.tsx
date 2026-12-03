import { useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { createCategory, getAllCategoriesForAdmin, updateCategory } from '../../api/categoryApi';
import type { Category } from '../../types/catalog';
import { getErrorMessage } from '../../utils/getErrorMessage';
import Button from '../../components/Button';
import Input from '../../components/Input';
import Loader from '../../components/Loader';
import ErrorMessage from '../../components/ErrorMessage';

// Admin: list of categories + one form to add or edit a category.
function AdminCategoriesPage() {
  const [categories, setCategories] = useState<Category[] | null>(null);
  const [error, setError] = useState('');
  const [reloadCounter, setReloadCounter] = useState(0);

  // Form values. editingId = null means "add new".
  const [editingId, setEditingId] = useState<number | null>(null);
  const [name, setName] = useState('');
  const [description, setDescription] = useState('');
  const [parentId, setParentId] = useState('');
  const [isActive, setIsActive] = useState(true);

  useEffect(() => {
    getAllCategoriesForAdmin()
      .then((data) => setCategories(data))
      .catch((err) => setError(getErrorMessage(err)));
  }, [reloadCounter]);

  function resetForm() {
    setEditingId(null);
    setName('');
    setDescription('');
    setParentId('');
    setIsActive(true);
  }

  function startEdit(category: Category) {
    setEditingId(category.id);
    setName(category.name);
    setDescription(category.description ?? '');
    setParentId(category.parentCategoryId ? String(category.parentCategoryId) : '');
    setIsActive(category.isActive);
    setError('');
  }

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    setError('');

    const request = {
      name,
      description: description === '' ? null : description,
      isActive,
      parentCategoryId: parentId === '' ? null : Number(parentId),
    };

    try {
      if (editingId === null) {
        await createCategory(request);
      } else {
        await updateCategory(editingId, request);
      }
      resetForm();
      setReloadCounter(reloadCounter + 1);
    } catch (err) {
      setError(getErrorMessage(err));
    }
  }

  if (!categories) {
    return error ? <ErrorMessage message={error} /> : <Loader text="Loading categories..." />;
  }

  // One table row for a category (sub = true adds an indent).
  function renderRow(category: Category, sub: boolean) {
    return (
      <tr key={category.id}>
        <td>{category.id}</td>
        <td>{sub ? `— ${category.name}` : <strong>{category.name}</strong>}</td>
        <td>{category.description}</td>
        <td>
          <span className={category.isActive ? 'badge badge-green' : 'badge badge-gray'}>
            {category.isActive ? 'Active' : 'Inactive'}
          </span>
        </td>
        <td><button className="link-button" onClick={() => startEdit(category)}>Edit</button></td>
      </tr>
    );
  }

  return (
    <div>
      <h1>Categories</h1>

      {error && <ErrorMessage message={error} />}

      <div className="card form-card">
        <h3>{editingId === null ? 'Add category' : `Edit category #${editingId}`}</h3>

        <form onSubmit={handleSubmit}>
          <Input label="Name" name="name" value={name} onChange={(e) => setName(e.target.value)} required />
          <Input label="Description" name="description" value={description}
            onChange={(e) => setDescription(e.target.value)} />

          <div className="form-field">
            <label htmlFor="parentId">Parent category (empty = top level)</label>
            <select id="parentId" className="input" value={parentId} onChange={(e) => setParentId(e.target.value)}>
              <option value="">-- none (top level) --</option>
              {/* Only top-level categories can be parents (2 levels only). */}
              {categories
                .filter((c) => c.id !== editingId)
                .map((c) => (
                  <option key={c.id} value={c.id}>{c.name}</option>
                ))}
            </select>
          </div>

          <label className="checkbox">
            <input type="checkbox" checked={isActive} onChange={(e) => setIsActive(e.target.checked)} />
            Active
          </label>

          <div className="button-row">
            <Button type="submit">{editingId === null ? 'Add' : 'Save'}</Button>
            {editingId !== null && (
              <Button type="button" variant="secondary" onClick={resetForm}>Cancel</Button>
            )}
          </div>
        </form>
      </div>

      <table className="table">
        <thead>
          <tr>
            <th>Id</th>
            <th>Name</th>
            <th>Description</th>
            <th>Status</th>
            <th></th>
          </tr>
        </thead>
        <tbody>
          {categories.map((parent) => [
            renderRow(parent, false),
            ...parent.subCategories.map((child) => renderRow(child, true)),
          ])}
        </tbody>
      </table>
    </div>
  );
}

export default AdminCategoriesPage;
