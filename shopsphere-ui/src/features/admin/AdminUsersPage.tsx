import { useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { changeUserRole, getAllUsers } from '../../api/adminApi';
import type { UserProfile } from '../../types/auth';
import type { PagedResult } from '../../types/catalog';
import Button from '../../components/Button';
import Pagination from '../../components/Pagination';
import { ALL_ROLES } from '../../types/auth';
import Loader from '../../components/Loader';
import ErrorMessage from '../../components/ErrorMessage';
import { getErrorMessage } from '../../utils/getErrorMessage';

// Super Admin page: see all users and change their role.
function AdminUsersPage() {
  const [result, setResult] = useState<PagedResult<UserProfile> | null>(null);
  const [error, setError] = useState('');
  const [searchInput, setSearchInput] = useState('');
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);

  // Load again when the search or the page changes.
  useEffect(() => {
    getAllUsers(search, page)
      .then((data) => setResult(data))
      .catch((err) => setError(getErrorMessage(err)));
  }, [search, page]);

  function handleSearch(event: FormEvent) {
    event.preventDefault();
    setSearch(searchInput.trim());
    setPage(1);
  }

  async function handleRoleChange(userId: number, newRole: string) {
    if (!result) {
      return;
    }
    setError('');
    try {
      const updatedUser = await changeUserRole(userId, newRole);
      // Replace the changed user in the list.
      setResult({ ...result, items: result.items.map((u) => (u.id === userId ? updatedUser : u)) });
    } catch (err) {
      setError(getErrorMessage(err));
    }
  }

  if (!result) {
    return error ? <ErrorMessage message={error} /> : <Loader text="Loading users..." />;
  }

  const users = result.items;

  return (
    <div>
      <h1>Users</h1>

      <form className="filters" onSubmit={handleSearch}>
        <input className="input" placeholder="Search by name or email" value={searchInput}
          onChange={(e) => setSearchInput(e.target.value)} />
        <Button type="submit">Search</Button>
      </form>

      {error && <ErrorMessage message={error} />}

      <table className="table">
        <thead>
          <tr>
            <th>Id</th>
            <th>Name</th>
            <th>Email</th>
            <th>Role</th>
          </tr>
        </thead>
        <tbody>
          {users.map((u) => (
            <tr key={u.id}>
              <td>{u.id}</td>
              <td>{u.firstName} {u.lastName}</td>
              <td>{u.email}</td>
              <td>
                <select value={u.roles[0] ?? ''} onChange={(e) => handleRoleChange(u.id, e.target.value)}>
                  {ALL_ROLES.map((role) => (
                    <option key={role} value={role}>{role}</option>
                  ))}
                </select>
              </td>
            </tr>
          ))}
        </tbody>
      </table>

      <Pagination page={result.page} totalPages={result.totalPages} onPageChange={setPage} />

      <p className="hint">A user gets the new role after they log in again (or after the next token refresh).</p>
    </div>
  );
}

export default AdminUsersPage;
