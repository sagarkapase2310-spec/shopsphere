// Same shape as the JSON returned by GET /api/health
export interface HealthResponse {
  status: string;
  database: string;
  environment: string;
  serverTimeUtc: string;
}
