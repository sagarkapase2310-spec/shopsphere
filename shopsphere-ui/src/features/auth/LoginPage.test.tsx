import { describe, expect, it, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { AxiosError, AxiosHeaders } from 'axios';
import type { AxiosResponse } from 'axios';
import LoginPage from './LoginPage';
import { AuthContext } from './authContext';
import type { AuthContextValue } from './authContext';
import { ROLES } from '../../types/auth';
import { fakeAuth, fakeUser } from '../../test/fakeAuth';

function renderLoginPage(auth: AuthContextValue) {
  render(
    <AuthContext.Provider value={auth}>
      <MemoryRouter initialEntries={['/login']}>
        <Routes>
          <Route path="/login" element={<LoginPage />} />
          <Route path="/" element={<h1>Home page</h1>} />
          <Route path="/admin" element={<h1>Admin home</h1>} />
        </Routes>
      </MemoryRouter>
    </AuthContext.Provider>,
  );
}

// Types the email + password and clicks "Login", like a real user.
async function fillAndSubmit(email: string, password: string) {
  await userEvent.type(screen.getByLabelText('Email'), email);
  await userEvent.type(screen.getByLabelText('Password'), password);
  await userEvent.click(screen.getByRole('button', { name: 'Login' }));
}

describe('LoginPage', () => {
  it('shows the API error message when the password is wrong', async () => {
    const response = {
      status: 401, statusText: '', headers: {}, config: { headers: new AxiosHeaders() },
      data: { message: 'Invalid email or password.' },
    } as AxiosResponse;
    const login = vi.fn().mockRejectedValue(new AxiosError('401', 'ERR_BAD_REQUEST', undefined, undefined, response));

    renderLoginPage(fakeAuth(null, { login }));
    await fillAndSubmit('ravi@test.com', 'wrong');

    expect(await screen.findByText('Invalid email or password.')).toBeInTheDocument();
    expect(login).toHaveBeenCalledWith({ email: 'ravi@test.com', password: 'wrong' });
  });

  it('sends a customer to the home page after login', async () => {
    const login = vi.fn().mockResolvedValue(fakeUser([ROLES.Customer]));

    renderLoginPage(fakeAuth(null, { login }));
    await fillAndSubmit('ravi@test.com', 'NewPass@123');

    expect(await screen.findByRole('heading', { name: 'Home page' })).toBeInTheDocument();
  });

  it('sends an admin to the admin area after login', async () => {
    const login = vi.fn().mockResolvedValue(fakeUser([ROLES.Admin]));

    renderLoginPage(fakeAuth(null, { login }));
    await fillAndSubmit('admin@shopsphere.com', 'Admin@123');

    expect(await screen.findByRole('heading', { name: 'Admin home' })).toBeInTheDocument();
  });
});
