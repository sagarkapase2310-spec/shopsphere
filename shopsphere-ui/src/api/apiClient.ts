import axios from 'axios';
import type { InternalAxiosRequestConfig } from 'axios';
import type { AuthResponse } from '../types/auth';
import { getAccessToken, notifySessionExpired, setAccessToken } from './tokenStore';

const baseURL = import.meta.env.VITE_API_BASE_URL;

// One shared axios object for the whole app.
// Every API call uses this, so the base URL is set in only one place.
const apiClient = axios.create({
  baseURL: baseURL,
  headers: {
    'Content-Type': 'application/json',
  },
  withCredentials: true, // send cookies (the refresh token cookie) to the API
});

// ---------------- Refresh the access token ----------------
// If many requests get 401 at the same time, we want only ONE refresh call.
// So we keep the running refresh in this variable and share it.
let refreshPromise: Promise<AuthResponse | null> | null = null;

export function refreshAccessToken(): Promise<AuthResponse | null> {
  if (!refreshPromise) {
    refreshPromise = axios
      .post<AuthResponse>(`${baseURL}/api/auth/refresh`, null, { withCredentials: true })
      .then((response) => {
        setAccessToken(response.data.accessToken);
        return response.data;
      })
      .catch(() => {
        setAccessToken(null);
        return null;
      })
      .finally(() => {
        refreshPromise = null;
      });
  }

  return refreshPromise;
}

// ---------------- Before every request ----------------
// Add "Authorization: Bearer <token>" if we have a token.
apiClient.interceptors.request.use((config) => {
  const token = getAccessToken();
  if (token) {
    config.headers.Authorization = `Bearer ${token}`;
  }
  return config;
});

// ---------------- After every response ----------------
// If the API says 401 (token expired), get a new token and try the request ONE more time.
apiClient.interceptors.response.use(
  (response) => response,
  async (error) => {
    const originalRequest = error.config as InternalAxiosRequestConfig & { _retry?: boolean };

    const isAuthCall = originalRequest?.url?.includes('/api/auth/');

    if (error.response?.status === 401 && originalRequest && !originalRequest._retry && !isAuthCall) {
      originalRequest._retry = true;

      const result = await refreshAccessToken();
      if (result) {
        originalRequest.headers.Authorization = `Bearer ${result.accessToken}`;
        return apiClient(originalRequest);
      }

      // Refresh failed -> the user must log in again.
      notifySessionExpired();
    }

    console.error('API error:', error.response?.data ?? error.message);
    return Promise.reject(error);
  },
);

export default apiClient;
