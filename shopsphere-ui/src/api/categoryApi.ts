import apiClient from './apiClient';
import type { Category, CategoryRequest } from '../types/catalog';

// Public: only active categories
export async function getCategories(): Promise<Category[]> {
  const response = await apiClient.get<Category[]>('/api/categories');
  return response.data;
}

// Admin: all categories (also inactive)
export async function getAllCategoriesForAdmin(): Promise<Category[]> {
  const response = await apiClient.get<Category[]>('/api/categories/manage');
  return response.data;
}

export async function createCategory(request: CategoryRequest): Promise<Category> {
  const response = await apiClient.post<Category>('/api/categories', request);
  return response.data;
}

export async function updateCategory(id: number, request: CategoryRequest): Promise<Category> {
  const response = await apiClient.put<Category>(`/api/categories/${id}`, request);
  return response.data;
}
