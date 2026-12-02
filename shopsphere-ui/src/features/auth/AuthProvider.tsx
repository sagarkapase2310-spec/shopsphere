import { useEffect, useState } from 'react';
import type { ReactNode } from 'react';
import * as authApi from '../../api/authApi';
import { refreshAccessToken } from '../../api/apiClient';
import { setAccessToken, setSessionExpiredHandler } from '../../api/tokenStore';
import type { LoginRequest, RegisterRequest, UserProfile } from '../../types/auth';
import { AuthContext } from './authContext';

// Wraps the whole app and keeps the logged-in user.
function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<UserProfile | null>(null);
  const [isLoading, setIsLoading] = useState(true);

  // When the app opens (or the page is reloaded):
  // try to get a new access token using the refresh token cookie.
  // If it works, the user is still logged in.
  useEffect(() => {
    refreshAccessToken().then((result) => {
      setUser(result ? result.user : null);
      setIsLoading(false);
    });

    // If a refresh fails later (session over), log the user out in the UI.
    setSessionExpiredHandler(() => setUser(null));

    return () => setSessionExpiredHandler(null);
  }, []);

  async function login(request: LoginRequest): Promise<UserProfile> {
    const result = await authApi.login(request);
    setAccessToken(result.accessToken);
    setUser(result.user);
    return result.user;
  }

  async function register(request: RegisterRequest): Promise<UserProfile> {
    const result = await authApi.register(request);
    setAccessToken(result.accessToken);
    setUser(result.user);
    return result.user;
  }

  async function logout(): Promise<void> {
    try {
      await authApi.logout();
    } finally {
      // Even if the API call fails, clear the user on this side.
      setAccessToken(null);
      setUser(null);
    }
  }

  function hasRole(...roles: string[]): boolean {
    if (!user) {
      return false;
    }
    return user.roles.some((role) => roles.includes(role));
  }

  const value = {
    user,
    isLoggedIn: user !== null,
    isLoading,
    login,
    register,
    logout,
    updateUser: setUser,
    hasRole,
  };

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export default AuthProvider;
