import apiClient from './apiClient';
import type { AuthResponse, LoginRequest, RegisterRequest, ResetPasswordRequest } from '../types/auth';

export async function login(request: LoginRequest): Promise<AuthResponse> {
  const response = await apiClient.post<AuthResponse>('/api/auth/login', request);
  return response.data;
}

export async function register(request: RegisterRequest): Promise<AuthResponse> {
  const response = await apiClient.post<AuthResponse>('/api/auth/register', request);
  return response.data;
}

export async function logout(): Promise<void> {
  await apiClient.post('/api/auth/logout');
}

export async function forgotPassword(email: string): Promise<string> {
  const response = await apiClient.post<{ message: string }>('/api/auth/forgot-password', { email });
  return response.data.message;
}

export async function resetPassword(request: ResetPasswordRequest): Promise<string> {
  const response = await apiClient.post<{ message: string }>('/api/auth/reset-password', request);
  return response.data.message;
}
