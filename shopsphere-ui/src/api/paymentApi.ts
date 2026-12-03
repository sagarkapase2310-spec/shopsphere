import apiClient from './apiClient';
import type { Payment } from '../types/payment';

// method: "CashOnDelivery" or "Online"
export async function initiatePayment(orderId: number, method: string): Promise<Payment> {
  const response = await apiClient.post<Payment>('/api/payments/initiate', { orderId, method });
  return response.data;
}

export async function getOrderPayments(orderId: number): Promise<Payment[]> {
  const response = await apiClient.get<Payment[]>(`/api/payments/order/${orderId}`);
  return response.data;
}

// Only for the test gateway page ("fake bank").
export async function completeTestPayment(gatewayOrderId: string, success: boolean): Promise<void> {
  await apiClient.post('/api/payments/test-gateway/complete', { gatewayOrderId, success });
}

// Staff
export async function verifyPayment(paymentId: number): Promise<Payment> {
  const response = await apiClient.post<Payment>(`/api/payments/${paymentId}/verify`);
  return response.data;
}

// Admin
export async function refundPayment(paymentId: number): Promise<Payment> {
  const response = await apiClient.post<Payment>(`/api/payments/${paymentId}/refund`);
  return response.data;
}
