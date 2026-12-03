import apiClient from './apiClient';
import type { Dashboard, ReportResult } from '../types/report';

export async function getDashboard(): Promise<Dashboard> {
  const response = await apiClient.get<Dashboard>('/api/admin/dashboard');
  return response.data;
}

// reportType: "sales", "products", "customers", "inventory", "order-status"
// from / to: "2026-12-01" (yyyy-mm-dd)
export async function getReport(reportType: string, from: string, to: string, groupBy: string): Promise<ReportResult> {
  const response = await apiClient.get<ReportResult>(`/api/admin/reports/${reportType}`, {
    params: { from, to, groupBy },
  });
  return response.data;
}

// Downloads the report as a CSV file.
// We cannot use a normal link, because the API needs our token in the header.
// So we download the file with axios (as a "blob") and then let the browser save it.
export async function downloadReportCsv(reportType: string, from: string, to: string, groupBy: string): Promise<void> {
  const response = await apiClient.get(`/api/admin/reports/${reportType}/export`, {
    params: { from, to, groupBy },
    responseType: 'blob',
  });

  const fileUrl = URL.createObjectURL(response.data);
  const link = document.createElement('a');
  link.href = fileUrl;
  link.download = `${reportType}-report-${from}-to-${to}.csv`;
  link.click();
  URL.revokeObjectURL(fileUrl);
}
