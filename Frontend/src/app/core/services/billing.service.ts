import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../models/api-response.model';
import {
  BillingRateConfigDto,
  ChargeCalculationPreview,
  PaymentDto,
  StorageChargeDto,
  TraderLedgerEntryDto,
  TraderOutstandingSummaryDto
} from '../models/billing.model';
import { PagedResult } from '../models/master.model';

@Injectable({
  providedIn: 'root'
})
export class BillingService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiBaseUrl}/billing`;

  getRateConfigs(): Observable<ApiResponse<BillingRateConfigDto[]>> {
    return this.http.get<ApiResponse<BillingRateConfigDto[]>>(`${this.baseUrl}/rate-configs`);
  }

  createRateConfig(payload: Record<string, unknown>): Observable<ApiResponse<BillingRateConfigDto>> {
    return this.http.post<ApiResponse<BillingRateConfigDto>>(`${this.baseUrl}/rate-configs`, payload);
  }

  previewCharge(payload: Record<string, unknown>): Observable<ApiResponse<ChargeCalculationPreview>> {
    return this.http.post<ApiResponse<ChargeCalculationPreview>>(`${this.baseUrl}/calculate-preview`, payload);
  }

  getCharges(traderId?: number | null, status?: string, page = 1, pageSize = 10): Observable<ApiResponse<PagedResult<StorageChargeDto>>> {
    let params = new HttpParams().set('page', String(page)).set('pageSize', String(pageSize));
    if (traderId) params = params.set('traderId', String(traderId));
    if (status) params = params.set('status', status);
    return this.http.get<ApiResponse<PagedResult<StorageChargeDto>>>(`${this.baseUrl}/charges`, { params });
  }

  createCharge(payload: Record<string, unknown>): Observable<ApiResponse<StorageChargeDto>> {
    return this.http.post<ApiResponse<StorageChargeDto>>(`${this.baseUrl}/charges`, payload);
  }

  cancelCharge(chargeId: number, reason: string): Observable<ApiResponse<StorageChargeDto>> {
    return this.http.post<ApiResponse<StorageChargeDto>>(`${this.baseUrl}/charges/${chargeId}/cancel`, { reason });
  }

  getPayments(traderId?: number | null, page = 1, pageSize = 10): Observable<ApiResponse<PagedResult<PaymentDto>>> {
    let params = new HttpParams().set('page', String(page)).set('pageSize', String(pageSize));
    if (traderId) params = params.set('traderId', String(traderId));
    return this.http.get<ApiResponse<PagedResult<PaymentDto>>>(`${this.baseUrl}/payments`, { params });
  }

  recordPayment(payload: Record<string, unknown>): Observable<ApiResponse<PaymentDto>> {
    return this.http.post<ApiResponse<PaymentDto>>(`${this.baseUrl}/payments`, payload);
  }

  fetchPaymentPdf(paymentId: number, download: boolean): Observable<Blob> {
    return this.http.get(`${this.baseUrl}/payments/${paymentId}/receipt-pdf`, {
      params: new HttpParams().set('download', String(download)),
      responseType: 'blob'
    });
  }

  getTraderLedger(traderId?: number | null, page = 1, pageSize = 15): Observable<ApiResponse<PagedResult<TraderLedgerEntryDto>>> {
    let params = new HttpParams().set('page', String(page)).set('pageSize', String(pageSize));
    if (traderId) params = params.set('traderId', String(traderId));
    return this.http.get<ApiResponse<PagedResult<TraderLedgerEntryDto>>>(`${this.baseUrl}/trader-ledger`, { params });
  }

  getOutstandingSummary(): Observable<ApiResponse<TraderOutstandingSummaryDto[]>> {
    return this.http.get<ApiResponse<TraderOutstandingSummaryDto[]>>(`${this.baseUrl}/outstanding-summary`);
  }
}
