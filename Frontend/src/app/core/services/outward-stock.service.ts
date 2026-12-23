import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../models/api-response.model';
import { PagedResult } from '../models/master.model';
import {
  AvailableLotAllocation,
  GatePassDto,
  OutwardDto,
  StockLedgerEntry,
  StockSummaryItem
} from '../models/outward-stock.model';

@Injectable({
  providedIn: 'root'
})
export class OutwardStockService {
  private readonly http = inject(HttpClient);
  private readonly apiBase = environment.apiBaseUrl;

  getStockSummary(paramsObj: {
    groupBy: 'trader' | 'lot' | 'warehouse' | 'godown' | 'stack';
    traderId?: number | null;
    warehouseId?: number | null;
    godownId?: number | null;
    grainId?: number | null;
  }): Observable<ApiResponse<StockSummaryItem[]>> {
    let params = new HttpParams().set('groupBy', paramsObj.groupBy);
    if (paramsObj.traderId) params = params.set('traderId', String(paramsObj.traderId));
    if (paramsObj.warehouseId) params = params.set('warehouseId', String(paramsObj.warehouseId));
    if (paramsObj.godownId) params = params.set('godownId', String(paramsObj.godownId));
    if (paramsObj.grainId) params = params.set('grainId', String(paramsObj.grainId));
    return this.http.get<ApiResponse<StockSummaryItem[]>>(`${this.apiBase}/stock/summary`, { params });
  }

  getLedger(paramsObj: {
    traderId?: number | null;
    warehouseId?: number | null;
    movementType?: string;
    sourceType?: string;
    fromDate?: string;
    toDate?: string;
    page?: number;
    pageSize?: number;
  }): Observable<ApiResponse<PagedResult<StockLedgerEntry>>> {
    let params = new HttpParams()
      .set('page', String(paramsObj.page ?? 1))
      .set('pageSize', String(paramsObj.pageSize ?? 15));
    if (paramsObj.traderId) params = params.set('traderId', String(paramsObj.traderId));
    if (paramsObj.warehouseId) params = params.set('warehouseId', String(paramsObj.warehouseId));
    if (paramsObj.movementType) params = params.set('movementType', paramsObj.movementType);
    if (paramsObj.sourceType) params = params.set('sourceType', paramsObj.sourceType);
    if (paramsObj.fromDate) params = params.set('fromDate', paramsObj.fromDate);
    if (paramsObj.toDate) params = params.set('toDate', paramsObj.toDate);
    return this.http.get<ApiResponse<PagedResult<StockLedgerEntry>>>(`${this.apiBase}/stock/ledger`, { params });
  }

  getOutwards(paramsObj: {
    search?: string;
    traderId?: number | null;
    warehouseId?: number | null;
    status?: string;
    page?: number;
    pageSize?: number;
  }): Observable<ApiResponse<PagedResult<OutwardDto>>> {
    let params = new HttpParams()
      .set('page', String(paramsObj.page ?? 1))
      .set('pageSize', String(paramsObj.pageSize ?? 10));
    if (paramsObj.search?.trim()) params = params.set('search', paramsObj.search.trim());
    if (paramsObj.traderId) params = params.set('traderId', String(paramsObj.traderId));
    if (paramsObj.warehouseId) params = params.set('warehouseId', String(paramsObj.warehouseId));
    if (paramsObj.status) params = params.set('status', paramsObj.status);
    return this.http.get<ApiResponse<PagedResult<OutwardDto>>>(`${this.apiBase}/outwards`, { params });
  }

  getAvailableAllocations(traderId: number, warehouseId?: number | null): Observable<ApiResponse<AvailableLotAllocation[]>> {
    let params = new HttpParams().set('traderId', String(traderId));
    if (warehouseId) params = params.set('warehouseId', String(warehouseId));
    return this.http.get<ApiResponse<AvailableLotAllocation[]>>(`${this.apiBase}/outwards/available-allocations`, { params });
  }

  createOutward(payload: {
    outwardDate: string;
    traderId: number;
    warehouseId: number;
    vehicleNo: string;
    driverName?: string | null;
    driverMobile?: string | null;
    deliveryOrderNo?: string | null;
    remarks?: string | null;
    lines: { lotId: number; allocationId: number; requestedBags: number; requestedWeight: number }[];
  }): Observable<ApiResponse<OutwardDto>> {
    return this.http.post<ApiResponse<OutwardDto>>(`${this.apiBase}/outwards`, payload);
  }

  approveOutward(outwardId: number): Observable<ApiResponse<OutwardDto>> {
    return this.http.post<ApiResponse<OutwardDto>>(`${this.apiBase}/outwards/${outwardId}/approve`, {});
  }

  generateGatePass(outwardId: number, securityGuardName?: string): Observable<ApiResponse<GatePassDto>> {
    return this.http.post<ApiResponse<GatePassDto>>(`${this.apiBase}/outwards/${outwardId}/gate-pass`, {
      securityGuardName
    });
  }

  cancelOutward(outwardId: number, reason: string): Observable<ApiResponse<OutwardDto>> {
    return this.http.post<ApiResponse<OutwardDto>>(`${this.apiBase}/outwards/${outwardId}/cancel`, { reason });
  }

  fetchOutwardPdf(outwardId: number, download: boolean): Observable<Blob> {
    return this.http.get(`${this.apiBase}/outwards/${outwardId}/pdf`, {
      params: new HttpParams().set('download', String(download)),
      responseType: 'blob'
    });
  }

  fetchGatePassPdf(outwardId: number, download: boolean): Observable<Blob> {
    return this.http.get(`${this.apiBase}/outwards/${outwardId}/gate-pass/pdf`, {
      params: new HttpParams().set('download', String(download)),
      responseType: 'blob'
    });
  }
}
