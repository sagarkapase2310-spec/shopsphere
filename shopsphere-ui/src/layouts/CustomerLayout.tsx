import { Link, Outlet, useNavigate } from 'react-router-dom';
import { useAuth } from '../features/auth/useAuth';
import { ROLES, STAFF_ROLES } from '../types/auth';

// Worked out once, outside the component.
const currentYear = new Date().getFullYear();

// Layout for normal customer pages: top menu + page content + footer.
// <Outlet /> is the place where the current page is shown.
function CustomerLayout() {
  const { user, isLoggedIn, logout, hasRole } = useAuth();
  const navigate = useNavigate();

  async function handleLogout() {
    await logout();
    navigate('/login');
  }

  return (
    <div className="layout">
      <header className="header">
        <Link to="/" className="logo">ShopSphere</Link>
        <nav className="nav">
          <Link to="/">Home</Link>

          {/* Show the Admin link only to staff. (The backend still checks the role.) */}
          {hasRole(...STAFF_ROLES) && <Link to="/admin">Admin</Link>}

          {/* Only customers have a cart. */}
          {hasRole(ROLES.Customer) && <Link to="/cart">🛒 Cart</Link>}
          {hasRole(ROLES.Customer) && <Link to="/orders">My orders</Link>}

          {isLoggedIn ? (
            <>
              <Link to="/profile">Hi, {user?.firstName}</Link>
              <button className="link-button" onClick={handleLogout}>Logout</button>
            </>
          ) : (
            <>
              <Link to="/login">Login</Link>
              <Link to="/register">Register</Link>
            </>
          )}
        </nav>
      </header>

      <main className="content">
        <Outlet />
      </main>

      <footer className="footer">© {currentYear} ShopSphere</footer>
    </div>
  );
}

export default CustomerLayout;
