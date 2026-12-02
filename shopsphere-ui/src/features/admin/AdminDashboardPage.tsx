import { useAuth } from '../auth/useAuth';

// Admin home page. Real reports will come in Phase 8.
function AdminDashboardPage() {
  const { user } = useAuth();

  return (
    <div>
      <h1>Admin Dashboard</h1>
      <p>Welcome, {user?.firstName}. Your role: {user?.roles.join(', ')}</p>
      <p>Admin pages will be added in the next phases.</p>
    </div>
  );
}

export default AdminDashboardPage;
