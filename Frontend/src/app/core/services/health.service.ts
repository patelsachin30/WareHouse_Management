import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse, DatabaseHealth, HealthStatus } from '../models/api-response.model';

@Injectable({
  providedIn: 'root'
})
export class HealthService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiBaseUrl}/health`;

  getApiHealth(): Observable<ApiResponse<HealthStatus>> {
    return this.http.get<ApiResponse<HealthStatus>>(this.baseUrl);
  }

  getDatabaseHealth(): Observable<ApiResponse<DatabaseHealth>> {
    return this.http.get<ApiResponse<DatabaseHealth>>(`${this.baseUrl}/db`);
  }
}
