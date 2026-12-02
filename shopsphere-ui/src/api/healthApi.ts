import apiClient from './apiClient';
import type { HealthResponse } from '../types/health';

// Calls GET /api/health
export async function getHealth(): Promise<HealthResponse> {
  const response = await apiClient.get<HealthResponse>('/api/health');
  return response.data;
}
