import { Route, Routes } from 'react-router-dom';
import CustomerLayout from '../layouts/CustomerLayout';
import AdminLayout from '../layouts/AdminLayout';
import HomePage from '../features/home/HomePage';
import LoginPage from '../features/auth/LoginPage';
import RegisterPage from '../features/auth/RegisterPage';
import ForgotPasswordPage from '../features/auth/ForgotPasswordPage';
import ResetPasswordPage from '../features/auth/ResetPasswordPage';
import ProfilePage from '../features/account/ProfilePage';
import AdminDashboardPage from '../features/admin/AdminDashboardPage';
import AdminUsersPage from '../features/admin/AdminUsersPage';
import ProtectedRoute from './ProtectedRoute';
import AccessDeniedPage from './AccessDeniedPage';
import NotFoundPage from './NotFoundPage';
import { ROLES, STAFF_ROLES } from '../types/auth';

// All the pages (URLs) of the app are listed here.
function AppRoutes() {
  return (
    <Routes>
      {/* Customer pages */}
      <Route element={<CustomerLayout />}>
        <Route path="/" element={<HomePage />} />
        <Route path="/login" element={<LoginPage />} />
        <Route path="/register" element={<RegisterPage />} />
        <Route path="/forgot-password" element={<ForgotPasswordPage />} />
        <Route path="/reset-password" element={<ResetPasswordPage />} />
        <Route path="/access-denied" element={<AccessDeniedPage />} />

        {/* Any logged-in user */}
        <Route path="/profile" element={<ProtectedRoute><ProfilePage /></ProtectedRoute>} />
      </Route>

      {/* Admin pages: only staff (Super Admin, Admin, Support Agent) */}
      <Route path="/admin" element={<ProtectedRoute roles={STAFF_ROLES}><AdminLayout /></ProtectedRoute>}>
        <Route index element={<AdminDashboardPage />} />

        {/* Super Admin only */}
        <Route path="users" element={<ProtectedRoute roles={[ROLES.SuperAdmin]}><AdminUsersPage /></ProtectedRoute>} />
      </Route>

      {/* Any other URL */}
      <Route path="*" element={<NotFoundPage />} />
    </Routes>
  );
}

export default AppRoutes;
