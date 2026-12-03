import apiClient from './apiClient';
import type { InventoryItem, InventoryReport, InventoryTransaction } from '../types/inventory';
import type { PagedResult } from '../types/catalog';

export async function getInventory(search: string, lowStockOnly: boolean, page: number): Promise<PagedResult<InventoryItem>> {
  const response = await apiClient.get<PagedResult<InventoryItem>>('/api/inventory', {
    params: { search, lowStockOnly, page },
  });
  return response.data;
}

export async function getInventoryReport(): Promise<InventoryReport> {
  const response = await apiClient.get<InventoryReport>('/api/inventory/report');
  return response.data;
}

export async function getStockHistory(productId: number): Promise<InventoryTransaction[]> {
  const response = await apiClient.get<InventoryTransaction[]>(`/api/inventory/${productId}/history`);
  return response.data;
}

// quantityChange: +20 = add, -3 = remove
export async function adjustStock(productId: number, quantityChange: number, reason: string): Promise<InventoryItem> {
  const response = await apiClient.post<InventoryItem>(`/api/inventory/${productId}/adjust`, { quantityChange, reason });
  return response.data;
}

export async function setLowStockThreshold(productId: number, lowStockThreshold: number): Promise<InventoryItem> {
  const response = await apiClient.put<InventoryItem>(`/api/inventory/${productId}/threshold`, { lowStockThreshold });
  return response.data;
}
