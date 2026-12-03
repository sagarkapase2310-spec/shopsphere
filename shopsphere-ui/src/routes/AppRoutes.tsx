import { Route, Routes } from 'react-router-dom';
import CustomerLayout from '../layouts/CustomerLayout';
import AdminLayout from '../layouts/AdminLayout';
import ProductListPage from '../features/products/ProductListPage';
import ProductDetailsPage from '../features/products/ProductDetailsPage';
import LoginPage from '../features/auth/LoginPage';
import RegisterPage from '../features/auth/RegisterPage';
import ForgotPasswordPage from '../features/auth/ForgotPasswordPage';
import ResetPasswordPage from '../features/auth/ResetPasswordPage';
import ProfilePage from '../features/account/ProfilePage';
import CartPage from '../features/cart/CartPage';
import CheckoutPage from '../features/checkout/CheckoutPage';
import MyOrdersPage from '../features/orders/MyOrdersPage';
import OrderDetailsPage from '../features/orders/OrderDetailsPage';
import TestGatewayPage from '../features/payments/TestGatewayPage';
import AdminOrdersPage from '../features/admin/AdminOrdersPage';
import AdminOrderDetailsPage from '../features/admin/AdminOrderDetailsPage';
import AdminDashboardPage from '../features/admin/AdminDashboardPage';
import AdminUsersPage from '../features/admin/AdminUsersPage';
import AdminProductsPage from '../features/admin/AdminProductsPage';
import AdminProductFormPage from '../features/admin/AdminProductFormPage';
import AdminCategoriesPage from '../features/admin/AdminCategoriesPage';
import AdminInventoryPage from '../features/admin/AdminInventoryPage';
import AdminStockHistoryPage from '../features/admin/AdminStockHistoryPage';
import AdminNotificationsPage from '../features/admin/AdminNotificationsPage';
import AdminReportsPage from '../features/admin/AdminReportsPage';
import ProtectedRoute from './ProtectedRoute';
import AccessDeniedPage from './AccessDeniedPage';
import NotFoundPage from './NotFoundPage';
import { ADMIN_ROLES, ROLES, STAFF_ROLES } from '../types/auth';

// All the pages (URLs) of the app are listed here.
function AppRoutes() {
  return (
    <Routes>
      {/* Customer pages */}
      <Route element={<CustomerLayout />}>
        <Route path="/" element={<ProductListPage />} />
        <Route path="/products/:id" element={<ProductDetailsPage />} />
        <Route path="/login" element={<LoginPage />} />
        <Route path="/register" element={<RegisterPage />} />
        <Route path="/forgot-password" element={<ForgotPasswordPage />} />
        <Route path="/reset-password" element={<ResetPasswordPage />} />
        <Route path="/access-denied" element={<AccessDeniedPage />} />

        {/* Any logged-in user */}
        <Route path="/profile" element={<ProtectedRoute><ProfilePage /></ProtectedRoute>} />

        {/* Customers only */}
        <Route path="/cart" element={<ProtectedRoute roles={[ROLES.Customer]}><CartPage /></ProtectedRoute>} />
        <Route path="/checkout" element={<ProtectedRoute roles={[ROLES.Customer]}><CheckoutPage /></ProtectedRoute>} />
        <Route path="/orders" element={<ProtectedRoute roles={[ROLES.Customer]}><MyOrdersPage /></ProtectedRoute>} />
        <Route path="/orders/:id" element={<ProtectedRoute roles={[ROLES.Customer]}><OrderDetailsPage /></ProtectedRoute>} />
        <Route path="/payment/test-gateway" element={<ProtectedRoute roles={[ROLES.Customer]}><TestGatewayPage /></ProtectedRoute>} />
      </Route>

      {/* Admin pages: only staff (Super Admin, Admin, Support Agent) */}
      <Route path="/admin" element={<ProtectedRoute roles={STAFF_ROLES}><AdminLayout /></ProtectedRoute>}>
        <Route index element={<AdminDashboardPage />} />

        {/* Orders: all staff */}
        <Route path="orders" element={<AdminOrdersPage />} />
        <Route path="orders/:id" element={<AdminOrderDetailsPage />} />

        {/* Catalog: Super Admin and Admin only */}
        <Route path="products" element={<ProtectedRoute roles={ADMIN_ROLES}><AdminProductsPage /></ProtectedRoute>} />
        <Route path="products/new" element={<ProtectedRoute roles={ADMIN_ROLES}><AdminProductFormPage /></ProtectedRoute>} />
        <Route path="products/:id/edit" element={<ProtectedRoute roles={ADMIN_ROLES}><AdminProductFormPage /></ProtectedRoute>} />
        <Route path="categories" element={<ProtectedRoute roles={ADMIN_ROLES}><AdminCategoriesPage /></ProtectedRoute>} />
        <Route path="inventory" element={<ProtectedRoute roles={ADMIN_ROLES}><AdminInventoryPage /></ProtectedRoute>} />
        <Route path="inventory/:productId" element={<ProtectedRoute roles={ADMIN_ROLES}><AdminStockHistoryPage /></ProtectedRoute>} />
        <Route path="notifications" element={<ProtectedRoute roles={ADMIN_ROLES}><AdminNotificationsPage /></ProtectedRoute>} />
        <Route path="reports" element={<ProtectedRoute roles={ADMIN_ROLES}><AdminReportsPage /></ProtectedRoute>} />

        {/* Super Admin only */}
        <Route path="users" element={<ProtectedRoute roles={[ROLES.SuperAdmin]}><AdminUsersPage /></ProtectedRoute>} />
      </Route>

      {/* Any other URL */}
      <Route path="*" element={<NotFoundPage />} />
    </Routes>
  );
}

export default AppRoutes;
