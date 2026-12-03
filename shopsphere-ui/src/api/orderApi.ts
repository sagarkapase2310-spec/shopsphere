import apiClient from './apiClient';
import type { OrderDetails, OrderListItem } from '../types/order';
import type { PagedResult } from '../types/catalog';

// ---------- Customer ----------

// idempotencyKey: one random id per checkout page.
// If the customer clicks "Place order" twice, the backend sees the same key and makes only ONE order.
export async function placeOrder(
  shippingAddressId: number,
  billingAddressId: number | null,
  idempotencyKey: string,
): Promise<OrderDetails> {
  const response = await apiClient.post<OrderDetails>(
    '/api/orders',
    { shippingAddressId, billingAddressId },
    { headers: { 'Idempotency-Key': idempotencyKey } },
  );
  return response.data;
}

// Paged: 10 orders per page
export async function getMyOrders(page: number): Promise<PagedResult<OrderListItem>> {
  const response = await apiClient.get<PagedResult<OrderListItem>>('/api/orders', { params: { page } });
  return response.data;
}

export async function getOrder(id: number): Promise<OrderDetails> {
  const response = await apiClient.get<OrderDetails>(`/api/orders/${id}`);
  return response.data;
}

export async function cancelOrder(id: number, reason: string): Promise<OrderDetails> {
  const response = await apiClient.post<OrderDetails>(`/api/orders/${id}/cancel`, { reason });
  return response.data;
}

// ---------- Staff ----------

export async function getAllOrders(status: string, search: string, page: number): Promise<PagedResult<OrderListItem>> {
  const response = await apiClient.get<PagedResult<OrderListItem>>('/api/orders/manage', {
    params: { status, search, page },
  });
  return response.data;
}

export async function changeOrderStatus(id: number, status: string, note: string): Promise<OrderDetails> {
  const response = await apiClient.put<OrderDetails>(`/api/orders/${id}/status`, { status, note });
  return response.data;
}
