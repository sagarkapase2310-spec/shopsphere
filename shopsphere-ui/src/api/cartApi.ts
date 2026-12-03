import apiClient from './apiClient';
import type { Cart } from '../types/cart';

// Note: we never send a price. The backend reads prices from the database.

export async function getCart(): Promise<Cart> {
  const response = await apiClient.get<Cart>('/api/cart');
  return response.data;
}

export async function addToCart(productId: number, quantity: number): Promise<Cart> {
  const response = await apiClient.post<Cart>('/api/cart/items', { productId, quantity });
  return response.data;
}

export async function updateCartItem(itemId: number, quantity: number): Promise<Cart> {
  const response = await apiClient.put<Cart>(`/api/cart/items/${itemId}`, { quantity });
  return response.data;
}

export async function removeCartItem(itemId: number): Promise<Cart> {
  const response = await apiClient.delete<Cart>(`/api/cart/items/${itemId}`);
  return response.data;
}

export async function clearCart(): Promise<Cart> {
  const response = await apiClient.delete<Cart>('/api/cart');
  return response.data;
}
