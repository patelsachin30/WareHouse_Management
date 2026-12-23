export interface ApiResponse<T> {
  success: boolean;
  message: string;
  data: T | null;
  errors?: string[] | null;
  timestampUtc: string;
}

export interface HealthStatus {
  application: string;
  status: string;
  environment: string;
  framework: string;
  version: string;
  serverTimeUtc: string;
}

export interface DatabaseHealth {
  isConnected: boolean;
  provider: string;
  serverVersion?: string | null;
  message?: string | null;
  checkedAtUtc: string;
}
