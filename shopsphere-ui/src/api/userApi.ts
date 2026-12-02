import apiClient from './apiClient';
import type { ChangePasswordRequest, UpdateProfileRequest, UserProfile } from '../types/auth';

export async function getMyProfile(): Promise<UserProfile> {
  const response = await apiClient.get<UserProfile>('/api/users/me');
  return response.data;
}

export async function updateMyProfile(request: UpdateProfileRequest): Promise<UserProfile> {
  const response = await apiClient.put<UserProfile>('/api/users/me', request);
  return response.data;
}

export async function changeMyPassword(request: ChangePasswordRequest): Promise<string> {
  const response = await apiClient.put<{ message: string }>('/api/users/me/password', request);
  return response.data.message;
}
