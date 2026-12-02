import { useEffect, useState } from 'react';
import { changeUserRole, getAllUsers } from '../../api/adminApi';
import type { UserProfile } from '../../types/auth';
import { ALL_ROLES } from '../../types/auth';
import Loader from '../../components/Loader';
import ErrorMessage from '../../components/ErrorMessage';
import { getErrorMessage } from '../../utils/getErrorMessage';

// Super Admin page: see all users and change their role.
function AdminUsersPage() {
  const [users, setUsers] = useState<UserProfile[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  // Load the users once when the page opens.
  useEffect(() => {
    getAllUsers()
      .then((data) => setUsers(data))
      .catch((err) => setError(getErrorMessage(err)))
      .finally(() => setLoading(false));
  }, []);

  async function handleRoleChange(userId: number, newRole: string) {
    setError('');
    try {
      const updatedUser = await changeUserRole(userId, newRole);
      // Replace the changed user in the list.
      setUsers(users.map((u) => (u.id === userId ? updatedUser : u)));
    } catch (err) {
      setError(getErrorMessage(err));
    }
  }

  if (loading) {
    return <Loader text="Loading users..." />;
  }

  return (
    <div>
      <h1>Users</h1>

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

      <p className="hint">A user gets the new role after they log in again (or after the next token refresh).</p>
    </div>
  );
}

export default AdminUsersPage;
