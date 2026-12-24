import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../models/api-response.model';
import { LookupItem, PagedResult } from '../models/master.model';

export interface MasterQueryParams {
  search?: string;
  isActive?: boolean | null;
  page?: number;
  pageSize?: number;
  warehouseId?: number | null;
  godownId?: number | null;
  traderType?: string | null;
}

@Injectable({
  providedIn: 'root'
})
export class MasterService {
  private readonly http = inject(HttpClient);
  private readonly apiBase = environment.apiBaseUrl;

  getPaged<T>(resource: string, query: MasterQueryParams): Observable<ApiResponse<PagedResult<T>>> {
    let params = new HttpParams()
      .set('page', String(query.page ?? 1))
      .set('pageSize', String(query.pageSize ?? 10));

    if (query.search?.trim()) params = params.set('search', query.search.trim());
    if (query.isActive !== null && query.isActive !== undefined) {
      params = params.set('isActive', String(query.isActive));
    }
    if (query.warehouseId) params = params.set('warehouseId', String(query.warehouseId));
    if (query.godownId) params = params.set('godownId', String(query.godownId));
    if (query.traderType?.trim()) params = params.set('traderType', query.traderType.trim());

    return this.http.get<ApiResponse<PagedResult<T>>>(`${this.apiBase}/${resource}`, { params });
  }

  getLookup(resource: string, extra?: Record<string, string | number>): Observable<ApiResponse<LookupItem[]>> {
    let params = new HttpParams();
    if (extra) {
      Object.entries(extra).forEach(([k, v]) => {
        if (v !== null && v !== undefined && v !== '') {
          params = params.set(k, String(v));
        }
      });
    }
    return this.http.get<ApiResponse<LookupItem[]>>(`${this.apiBase}/${resource}/lookup`, { params });
  }

  getNextCode(resource: string, extra?: Record<string, string | number>): Observable<ApiResponse<string>> {
    let params = new HttpParams();
    if (extra) {
      Object.entries(extra).forEach(([k, v]) => {
        if (v !== null && v !== undefined && v !== '') {
          params = params.set(k, String(v));
        }
      });
    }
    return this.http.get<ApiResponse<string>>(`${this.apiBase}/${resource}/next-code`, { params });
  }

  create<T>(resource: string, payload: unknown): Observable<ApiResponse<T>> {
    return this.http.post<ApiResponse<T>>(`${this.apiBase}/${resource}`, payload);
  }

  update<T>(resource: string, id: number, payload: unknown): Observable<ApiResponse<T>> {
    return this.http.put<ApiResponse<T>>(`${this.apiBase}/${resource}/${id}`, payload);
  }

  updateStatus<T>(resource: string, id: number, isActive: boolean): Observable<ApiResponse<T>> {
    return this.http.patch<ApiResponse<T>>(`${this.apiBase}/${resource}/${id}/status`, { isActive });
  }
}
