import { describe, expect, it } from 'vitest';
import { render, screen } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import ProtectedRoute from './ProtectedRoute';
import { AuthContext } from '../features/auth/authContext';
import type { AuthContextValue } from '../features/auth/authContext';
import { ROLES, STAFF_ROLES } from '../types/auth';
import { fakeAuth, fakeUser } from '../test/fakeAuth';

// Opens "/admin" (protected for staff) with the given login state, and shows which page we end up on.
function renderAdminPage(auth: AuthContextValue) {
  render(
    <AuthContext.Provider value={auth}>
      <MemoryRouter initialEntries={['/admin']}>
        <Routes>
          <Route path="/admin" element={<ProtectedRoute roles={STAFF_ROLES}><h1>Admin page</h1></ProtectedRoute>} />
          <Route path="/login" element={<h1>Login page</h1>} />
          <Route path="/access-denied" element={<h1>Access denied page</h1>} />
        </Routes>
      </MemoryRouter>
    </AuthContext.Provider>,
  );
}

describe('ProtectedRoute', () => {
  it('sends a visitor who is not logged in to the login page', () => {
    renderAdminPage(fakeAuth(null));

    expect(screen.getByRole('heading', { name: 'Login page' })).toBeInTheDocument();
    expect(screen.queryByText('Admin page')).not.toBeInTheDocument();
  });

  it('sends a customer to "access denied"', () => {
    renderAdminPage(fakeAuth(fakeUser([ROLES.Customer])));

    expect(screen.getByRole('heading', { name: 'Access denied page' })).toBeInTheDocument();
  });

  it('shows the page to an admin', () => {
    renderAdminPage(fakeAuth(fakeUser([ROLES.Admin])));

    expect(screen.getByRole('heading', { name: 'Admin page' })).toBeInTheDocument();
  });

  it('shows a loader while the login is being checked', () => {
    renderAdminPage(fakeAuth(null, { isLoading: true }));

    expect(screen.getByText('Checking login...')).toBeInTheDocument();
  });
});
