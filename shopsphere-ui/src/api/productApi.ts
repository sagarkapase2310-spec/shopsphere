import apiClient from './apiClient';
import type { PagedResult, ProductDetails, ProductListItem, ProductRequest } from '../types/catalog';

// ---------- Public ----------

// queryString example: "search=phone&categoryId=1&sortBy=price_asc&page=2"
export async function getProducts(queryString: string): Promise<PagedResult<ProductListItem>> {
  const response = await apiClient.get<PagedResult<ProductListItem>>(`/api/products?${queryString}`);
  return response.data;
}

export async function getProduct(id: number): Promise<ProductDetails> {
  const response = await apiClient.get<ProductDetails>(`/api/products/${id}`);
  return response.data;
}

// ---------- Admin ----------

export async function getProductsForAdmin(queryString: string): Promise<PagedResult<ProductListItem>> {
  const response = await apiClient.get<PagedResult<ProductListItem>>(`/api/products/manage?${queryString}`);
  return response.data;
}

export async function getProductForAdmin(id: number): Promise<ProductDetails> {
  const response = await apiClient.get<ProductDetails>(`/api/products/manage/${id}`);
  return response.data;
}

export async function createProduct(request: ProductRequest): Promise<ProductDetails> {
  const response = await apiClient.post<ProductDetails>('/api/products', request);
  return response.data;
}

export async function updateProduct(id: number, request: ProductRequest): Promise<ProductDetails> {
  const response = await apiClient.put<ProductDetails>(`/api/products/${id}`, request);
  return response.data;
}

export async function deleteProduct(id: number): Promise<void> {
  await apiClient.delete(`/api/products/${id}`);
}

export async function uploadProductImage(id: number, file: File): Promise<ProductDetails> {
  // Files are sent as "form data", not JSON.
  const formData = new FormData();
  formData.append('file', file);

  const response = await apiClient.post<ProductDetails>(`/api/products/${id}/images`, formData, {
    headers: { 'Content-Type': 'multipart/form-data' },
  });
  return response.data;
}

export async function deleteProductImage(id: number, imageId: number): Promise<ProductDetails> {
  const response = await apiClient.delete<ProductDetails>(`/api/products/${id}/images/${imageId}`);
  return response.data;
}

export async function setMainProductImage(id: number, imageId: number): Promise<ProductDetails> {
  const response = await apiClient.put<ProductDetails>(`/api/products/${id}/images/${imageId}/main`);
  return response.data;
}
