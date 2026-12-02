import { createContext } from 'react';
import type { LoginRequest, RegisterRequest, UserProfile } from '../../types/auth';

// Everything about the logged-in user that any page can use (through useAuth()).
export interface AuthContextValue {
  user: UserProfile | null;
  isLoggedIn: boolean;
  isLoading: boolean; // true while we check (on page load) if the user is already logged in
  login: (request: LoginRequest) => Promise<UserProfile>;
  register: (request: RegisterRequest) => Promise<UserProfile>;
  logout: () => Promise<void>;
  updateUser: (user: UserProfile) => void;
  hasRole: (...roles: string[]) => boolean;
}

export const AuthContext = createContext<AuthContextValue | null>(null);
