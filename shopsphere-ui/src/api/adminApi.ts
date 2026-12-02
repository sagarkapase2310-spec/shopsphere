import apiClient from './apiClient';
import type { UserProfile } from '../types/auth';

// Super Admin only
export async function getAllUsers(): Promise<UserProfile[]> {
  const response = await apiClient.get<UserProfile[]>('/api/admin/users');
  return response.data;
}

// Super Admin only
export async function changeUserRole(userId: number, role: string): Promise<UserProfile> {
  const response = await apiClient.put<UserProfile>(`/api/admin/users/${userId}/role`, { role });
  return response.data;
}
