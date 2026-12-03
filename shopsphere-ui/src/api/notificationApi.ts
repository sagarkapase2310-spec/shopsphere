import apiClient from './apiClient';
import type { PagedResult } from '../types/catalog';

// Same shape as the backend NotificationDto
export interface NotificationItem {
  id: number;
  userId: number | null;
  toEmail: string;
  type: string;
  subject: string;
  body: string;
  status: string; // "Pending", "Sent", "Failed"
  attempts: number;
  lastError: string | null;
  createdAt: string;
  sentAt: string | null;
}

export async function getNotifications(status: string, page: number): Promise<PagedResult<NotificationItem>> {
  const response = await apiClient.get<PagedResult<NotificationItem>>('/api/admin/notifications', {
    params: { status, page },
  });
  return response.data;
}

export async function resendNotification(id: number): Promise<void> {
  await apiClient.post(`/api/admin/notifications/${id}/resend`);
}

// Puts a short cookie in the browser so the Hangfire dashboard knows we are an admin.
export async function getHangfireAccess(): Promise<void> {
  await apiClient.post('/api/admin/hangfire-access');
}
