import { Link, Outlet, useNavigate } from 'react-router-dom';
import { useAuth } from '../features/auth/useAuth';
import { ROLES } from '../types/auth';

// Layout for admin pages: side menu on the left + page content on the right.
function AdminLayout() {
  const { user, logout, hasRole } = useAuth();
  const navigate = useNavigate();

  async function handleLogout() {
    await logout();
    navigate('/login');
  }

  return (
    <div className="admin-layout">
      <aside className="sidebar">
        <h2>Admin</h2>
        <span className="sidebar-user">{user?.email}</span>

        <Link to="/admin">Dashboard</Link>
        {hasRole(ROLES.SuperAdmin) && <Link to="/admin/users">Users</Link>}
        <Link to="/profile">My profile</Link>
        <Link to="/">Back to shop</Link>
        <button className="link-button sidebar-logout" onClick={handleLogout}>Logout</button>
      </aside>

      <main className="content">
        <Outlet />
      </main>
    </div>
  );
}

export default AdminLayout;
