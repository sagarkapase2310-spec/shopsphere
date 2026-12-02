import type { ReactNode } from 'react';
import { Navigate, useLocation } from 'react-router-dom';
import { useAuth } from '../features/auth/useAuth';
import Loader from '../components/Loader';

interface ProtectedRouteProps {
  children: ReactNode;
  roles?: string[]; // if given, the user must have one of these roles
}

// Protects a page:
//  - not logged in      -> go to /login (and come back after login)
//  - wrong role         -> go to /access-denied
// Remember: this only hides pages. The real security check is on the backend.
function ProtectedRoute({ children, roles }: ProtectedRouteProps) {
  const { isLoggedIn, isLoading, hasRole } = useAuth();
  const location = useLocation();

  if (isLoading) {
    return <Loader text="Checking login..." />;
  }

  if (!isLoggedIn) {
    return <Navigate to="/login" replace state={{ from: location.pathname }} />;
  }

  if (roles && !hasRole(...roles)) {
    return <Navigate to="/access-denied" replace />;
  }

  return <>{children}</>;
}

export default ProtectedRoute;
