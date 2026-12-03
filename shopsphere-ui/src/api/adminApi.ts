import apiClient from './apiClient';
import type { UserProfile } from '../types/auth';
import type { PagedResult } from '../types/catalog';

// Super Admin only (paged: 20 users per page)
export async function getAllUsers(search: string, page: number): Promise<PagedResult<UserProfile>> {
  const response = await apiClient.get<PagedResult<UserProfile>>('/api/admin/users', {
    params: { search, page },
  });
  return response.data;
}

// Super Admin only
export async function changeUserRole(userId: number, role: string): Promise<UserProfile> {
  const response = await apiClient.put<UserProfile>(`/api/admin/users/${userId}/role`, { role });
  return response.data;
}
