import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../models/api-response.model';
import { PagedResult } from '../models/master.model';
import {
  CreateLotAllocationItem,
  CreateLotRequest,
  LotAllocationDto,
  LotDto,
  LotFilterParams,
  QualityTestDto,
  SaveQualityTestRequest
} from '../models/quality-lot.model';

@Injectable({
  providedIn: 'root'
})
export class QualityLotService {
  private readonly http = inject(HttpClient);
  private readonly apiBase = environment.apiBaseUrl;

  // Quality Inspections
  getQualityTests(paramsObj: {
    inwardId?: number | null;
    grainId?: number | null;
    gradeCode?: string;
    page?: number;
    pageSize?: number;
  }): Observable<ApiResponse<PagedResult<QualityTestDto>>> {
    let params = new HttpParams()
      .set('page', String(paramsObj.page ?? 1))
      .set('pageSize', String(paramsObj.pageSize ?? 10));
    if (paramsObj.inwardId) params = params.set('inwardId', String(paramsObj.inwardId));
    if (paramsObj.grainId) params = params.set('grainId', String(paramsObj.grainId));
    if (paramsObj.gradeCode) params = params.set('gradeCode', paramsObj.gradeCode);
    return this.http.get<ApiResponse<PagedResult<QualityTestDto>>>(`${this.apiBase}/quality-tests`, { params });
  }

  createQualityTest(payload: SaveQualityTestRequest): Observable<ApiResponse<QualityTestDto>> {
    return this.http.post<ApiResponse<QualityTestDto>>(`${this.apiBase}/quality-tests`, payload);
  }

  // Lots & Allocations
  getLots(filter: LotFilterParams): Observable<ApiResponse<PagedResult<LotDto>>> {
    let params = new HttpParams()
      .set('page', String(filter.page ?? 1))
      .set('pageSize', String(filter.pageSize ?? 10));
    if (filter.traderId) params = params.set('traderId', String(filter.traderId));
    if (filter.grainId) params = params.set('grainId', String(filter.grainId));
    if (filter.warehouseId) params = params.set('warehouseId', String(filter.warehouseId));
    if (filter.godownId) params = params.set('godownId', String(filter.godownId));
    if (filter.stackId) params = params.set('stackId', String(filter.stackId));
    if (filter.lotNo?.trim()) params = params.set('lotNo', filter.lotNo.trim());
    if (filter.fromDate) params = params.set('fromDate', filter.fromDate);
    if (filter.toDate) params = params.set('toDate', filter.toDate);
    if (filter.status?.trim()) params = params.set('status', filter.status.trim());
    return this.http.get<ApiResponse<PagedResult<LotDto>>>(`${this.apiBase}/lots`, { params });
  }

  getLotById(lotId: number): Observable<ApiResponse<LotDto>> {
    return this.http.get<ApiResponse<LotDto>>(`${this.apiBase}/lots/${lotId}`);
  }

  getAllocationHistory(lotId: number): Observable<ApiResponse<LotAllocationDto[]>> {
    return this.http.get<ApiResponse<LotAllocationDto[]>>(`${this.apiBase}/lots/${lotId}/allocations`);
  }

  createLot(payload: CreateLotRequest): Observable<ApiResponse<LotDto>> {
    return this.http.post<ApiResponse<LotDto>>(`${this.apiBase}/lots`, payload);
  }

  allocateLot(lotId: number, allocations: CreateLotAllocationItem[]): Observable<ApiResponse<LotDto>> {
    return this.http.post<ApiResponse<LotDto>>(`${this.apiBase}/lots/${lotId}/allocate`, { allocations });
  }
}
