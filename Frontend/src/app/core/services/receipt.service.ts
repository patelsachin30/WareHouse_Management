import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../models/api-response.model';
import { PagedResult } from '../models/master.model';
import {
  CreateReceiptRequest,
  EligibleLotForReceipt,
  WarehouseReceiptDto
} from '../models/receipt.model';

@Injectable({
  providedIn: 'root'
})
export class ReceiptService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiBaseUrl}/receipts`;

  getPaged(filter: {
    search?: string;
    traderId?: number | null;
    warehouseId?: number | null;
    status?: string;
    fromDate?: string;
    toDate?: string;
    page?: number;
    pageSize?: number;
  }): Observable<ApiResponse<PagedResult<WarehouseReceiptDto>>> {
    let params = new HttpParams()
      .set('page', String(filter.page ?? 1))
      .set('pageSize', String(filter.pageSize ?? 10));
    if (filter.search?.trim()) params = params.set('search', filter.search.trim());
    if (filter.traderId) params = params.set('traderId', String(filter.traderId));
    if (filter.warehouseId) params = params.set('warehouseId', String(filter.warehouseId));
    if (filter.status?.trim()) params = params.set('status', filter.status.trim());
    if (filter.fromDate) params = params.set('fromDate', filter.fromDate);
    if (filter.toDate) params = params.set('toDate', filter.toDate);
    return this.http.get<ApiResponse<PagedResult<WarehouseReceiptDto>>>(this.baseUrl, { params });
  }

  getEligibleLots(traderId?: number | null, warehouseId?: number | null): Observable<ApiResponse<EligibleLotForReceipt[]>> {
    let params = new HttpParams();
    if (traderId) params = params.set('traderId', String(traderId));
    if (warehouseId) params = params.set('warehouseId', String(warehouseId));
    return this.http.get<ApiResponse<EligibleLotForReceipt[]>>(`${this.baseUrl}/eligible-lots`, { params });
  }

  getById(receiptId: number): Observable<ApiResponse<WarehouseReceiptDto>> {
    return this.http.get<ApiResponse<WarehouseReceiptDto>>(`${this.baseUrl}/${receiptId}`);
  }

  create(payload: CreateReceiptRequest): Observable<ApiResponse<WarehouseReceiptDto>> {
    return this.http.post<ApiResponse<WarehouseReceiptDto>>(this.baseUrl, payload);
  }

  fetchPdf(receiptId: number, download: boolean, reprint: boolean): Observable<Blob> {
    const params = new HttpParams()
      .set('download', String(download))
      .set('reprint', String(reprint));
    return this.http.get(`${this.baseUrl}/${receiptId}/pdf`, {
      params,
      responseType: 'blob'
    });
  }

  requestCancellation(receiptId: number, reason: string): Observable<ApiResponse<WarehouseReceiptDto>> {
    return this.http.post<ApiResponse<WarehouseReceiptDto>>(
      `${this.baseUrl}/${receiptId}/request-cancellation`,
      { reason }
    );
  }

  approveCancellation(receiptId: number, remarks?: string): Observable<ApiResponse<WarehouseReceiptDto>> {
    return this.http.post<ApiResponse<WarehouseReceiptDto>>(
      `${this.baseUrl}/${receiptId}/approve-cancellation`,
      { remarks }
    );
  }

  rejectCancellation(receiptId: number, remarks?: string): Observable<ApiResponse<WarehouseReceiptDto>> {
    return this.http.post<ApiResponse<WarehouseReceiptDto>>(
      `${this.baseUrl}/${receiptId}/reject-cancellation`,
      { remarks }
    );
  }
}
