import { vi } from 'vitest';
import type { AuthContextValue } from '../features/auth/authContext';
import type { UserProfile } from '../types/auth';

// A pretend logged-in user for tests.
export function fakeUser(roles: string[]): UserProfile {
  return {
    id: 1,
    email: 'test@test.com',
    firstName: 'Test',
    lastName: 'User',
    phoneNumber: null,
    roles,
  };
}

// A pretend AuthContext value. Tests can change any part with "overrides".
// It does NOT call the API: login, logout... are "vi.fn()" fakes.
export function fakeAuth(user: UserProfile | null, overrides: Partial<AuthContextValue> = {}): AuthContextValue {
  return {
    user,
    isLoggedIn: user !== null,
    isLoading: false,
    login: vi.fn(),
    register: vi.fn(),
    logout: vi.fn(),
    updateUser: vi.fn(),
    hasRole: (...roles: string[]) => (user ? user.roles.some((r) => roles.includes(r)) : false),
    ...overrides,
  };
}
