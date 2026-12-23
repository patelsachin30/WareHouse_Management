import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../models/api-response.model';

export interface ReportDefinition {
  reportKey: string;
  title: string;
  category: string;
  description: string;
}

export interface ReportTableResult {
  reportKey: string;
  title: string;
  filterSummary: string;
  columns: string[];
  rows: string[][];
  totalCount: number;
  page: number;
  pageSize: number;
  generatedAtUtc: string;
}

export interface ReportFilter {
  fromDate?: string;
  toDate?: string;
  traderId?: number | null;
  warehouseId?: number | null;
  grainId?: number | null;
  page?: number;
  pageSize?: number;
}

@Injectable({
  providedIn: 'root'
})
export class ReportService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiBaseUrl}/reports`;

  getCatalog(): Observable<ApiResponse<ReportDefinition[]>> {
    return this.http.get<ApiResponse<ReportDefinition[]>>(`${this.baseUrl}/catalog`);
  }

  runReport(reportKey: string, filter: ReportFilter): Observable<ApiResponse<ReportTableResult>> {
    return this.http.get<ApiResponse<ReportTableResult>>(`${this.baseUrl}/${reportKey}`, {
      params: this.toParams(filter)
    });
  }

  exportExcel(reportKey: string, filter: ReportFilter): Observable<Blob> {
    return this.http.get(`${this.baseUrl}/${reportKey}/excel`, {
      params: this.toParams(filter),
      responseType: 'blob'
    });
  }

  exportPdf(reportKey: string, filter: ReportFilter, download: boolean): Observable<Blob> {
    const params = this.toParams(filter).set('download', String(download));
    return this.http.get(`${this.baseUrl}/${reportKey}/pdf`, {
      params,
      responseType: 'blob'
    });
  }

  private toParams(filter: ReportFilter): HttpParams {
    let params = new HttpParams()
      .set('page', String(filter.page ?? 1))
      .set('pageSize', String(filter.pageSize ?? 20));
    if (filter.fromDate) params = params.set('fromDate', filter.fromDate);
    if (filter.toDate) params = params.set('toDate', filter.toDate);
    if (filter.traderId) params = params.set('traderId', String(filter.traderId));
    if (filter.warehouseId) params = params.set('warehouseId', String(filter.warehouseId));
    if (filter.grainId) params = params.set('grainId', String(filter.grainId));
    return params;
  }
}
