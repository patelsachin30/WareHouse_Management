import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../models/api-response.model';
import {
  InwardDto,
  InwardFilterParams,
  InwardWeighmentDto,
  SaveInwardRequest
} from '../models/inward.model';
import { PagedResult } from '../models/master.model';

@Injectable({
  providedIn: 'root'
})
export class InwardService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiBaseUrl}/inwards`;

  getPaged(filter: InwardFilterParams): Observable<ApiResponse<PagedResult<InwardDto>>> {
    let params = new HttpParams()
      .set('page', String(filter.page ?? 1))
      .set('pageSize', String(filter.pageSize ?? 10));

    if (filter.search?.trim()) params = params.set('search', filter.search.trim());
    if (filter.traderId) params = params.set('traderId', String(filter.traderId));
    if (filter.warehouseId) params = params.set('warehouseId', String(filter.warehouseId));
    if (filter.vehicleNo?.trim()) params = params.set('vehicleNo', filter.vehicleNo.trim());
    if (filter.fromDate) params = params.set('fromDate', filter.fromDate);
    if (filter.toDate) params = params.set('toDate', filter.toDate);
    if (filter.status?.trim()) params = params.set('status', filter.status.trim());

    return this.http.get<ApiResponse<PagedResult<InwardDto>>>(this.baseUrl, { params });
  }

  getById(inwardId: number): Observable<ApiResponse<InwardDto>> {
    return this.http.get<ApiResponse<InwardDto>>(`${this.baseUrl}/${inwardId}`);
  }

  getReadyForLots(): Observable<ApiResponse<InwardDto[]>> {
    return this.http.get<ApiResponse<InwardDto[]>>(`${this.baseUrl}/ready-for-lots`);
  }

  create(payload: SaveInwardRequest): Observable<ApiResponse<InwardDto>> {
    return this.http.post<ApiResponse<InwardDto>>(this.baseUrl, payload);
  }

  update(inwardId: number, payload: SaveInwardRequest): Observable<ApiResponse<InwardDto>> {
    return this.http.put<ApiResponse<InwardDto>>(`${this.baseUrl}/${inwardId}`, payload);
  }

  submit(inwardId: number): Observable<ApiResponse<InwardDto>> {
    return this.http.post<ApiResponse<InwardDto>>(`${this.baseUrl}/${inwardId}/submit`, {});
  }

  addWeighment(
    inwardId: number,
    payload: InwardWeighmentDto
  ): Observable<ApiResponse<InwardWeighmentDto>> {
    return this.http.post<ApiResponse<InwardWeighmentDto>>(
      `${this.baseUrl}/${inwardId}/weighments`,
      payload
    );
  }

  cancel(inwardId: number, reason: string): Observable<ApiResponse<InwardDto>> {
    return this.http.patch<ApiResponse<InwardDto>>(`${this.baseUrl}/${inwardId}/cancel`, {
      reason
    });
  }
}
