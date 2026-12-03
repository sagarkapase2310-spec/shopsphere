import { Link, Outlet, useNavigate } from 'react-router-dom';
import { useAuth } from '../features/auth/useAuth';
import { ADMIN_ROLES, ROLES } from '../types/auth';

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
        <Link to="/admin/orders">Orders</Link>

        {/* Only Super Admin and Admin can manage the catalog. */}
        {hasRole(...ADMIN_ROLES) && (
          <>
            <Link to="/admin/products">Products</Link>
            <Link to="/admin/categories">Categories</Link>
            <Link to="/admin/inventory">Inventory</Link>
            <Link to="/admin/notifications">Notifications</Link>
            <Link to="/admin/reports">Reports</Link>
          </>
        )}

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
