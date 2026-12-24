import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../models/api-response.model';
import { PagedResult } from '../models/master.model';
import {
  OnboardOrganizationPayload,
  PlatformAuditLog,
  PlatformOrganization,
  PlatformSummary,
  PlatformWarehouseStock,
  SaveSubscriptionPlanPayload,
  SubscriptionPlan,
  UpdateOrganizationPlanPayload
} from '../models/platform.model';

@Injectable({
  providedIn: 'root'
})
export class PlatformService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiBaseUrl}/platform`;

  getSummary(): Observable<ApiResponse<PlatformSummary>> {
    return this.http.get<ApiResponse<PlatformSummary>>(`${this.baseUrl}/summary`);
  }

  getOrganizations(query: {
    search?: string;
    subscriptionStatus?: string;
    subscriptionPlan?: string;
    page?: number;
    pageSize?: number;
  }): Observable<ApiResponse<PagedResult<PlatformOrganization>>> {
    let params = new HttpParams()
      .set('page', String(query.page ?? 1))
      .set('pageSize', String(query.pageSize ?? 10));

    if (query.search?.trim()) params = params.set('search', query.search.trim());
    if (query.subscriptionStatus?.trim()) params = params.set('subscriptionStatus', query.subscriptionStatus.trim());
    if (query.subscriptionPlan?.trim()) params = params.set('subscriptionPlan', query.subscriptionPlan.trim());

    return this.http.get<ApiResponse<PagedResult<PlatformOrganization>>>(`${this.baseUrl}/organizations`, { params });
  }

  getNextOrganizationCode(): Observable<ApiResponse<string>> {
    return this.http.get<ApiResponse<string>>(`${this.baseUrl}/organizations/next-code`);
  }

  onboard(payload: OnboardOrganizationPayload): Observable<ApiResponse<PlatformOrganization>> {
    return this.http.post<ApiResponse<PlatformOrganization>>(`${this.baseUrl}/organizations`, payload);
  }

  update(orgId: number, payload: UpdateOrganizationPlanPayload): Observable<ApiResponse<PlatformOrganization>> {
    return this.http.put<ApiResponse<PlatformOrganization>>(`${this.baseUrl}/organizations/${orgId}`, payload);
  }

  resetAdminPassword(orgId: number, newPassword: string): Observable<ApiResponse<object>> {
    return this.http.post<ApiResponse<object>>(`${this.baseUrl}/organizations/${orgId}/reset-admin-password`, {
      newPassword
    });
  }

  getPlans(): Observable<ApiResponse<SubscriptionPlan[]>> {
    return this.http.get<ApiResponse<SubscriptionPlan[]>>(`${this.baseUrl}/plans`);
  }

  createPlan(payload: SaveSubscriptionPlanPayload): Observable<ApiResponse<SubscriptionPlan>> {
    return this.http.post<ApiResponse<SubscriptionPlan>>(`${this.baseUrl}/plans`, payload);
  }

  updatePlan(planId: number, payload: SaveSubscriptionPlanPayload): Observable<ApiResponse<SubscriptionPlan>> {
    return this.http.put<ApiResponse<SubscriptionPlan>>(`${this.baseUrl}/plans/${planId}`, payload);
  }

  renew(orgId: number): Observable<ApiResponse<PlatformOrganization>> {
    return this.http.post<ApiResponse<PlatformOrganization>>(`${this.baseUrl}/organizations/${orgId}/renew`, {});
  }

  getAuditLogs(query: {
    actionType?: string;
    search?: string;
    page?: number;
    pageSize?: number;
  }): Observable<ApiResponse<PagedResult<PlatformAuditLog>>> {
    let params = new HttpParams()
      .set('page', String(query.page ?? 1))
      .set('pageSize', String(query.pageSize ?? 20));
    if (query.actionType?.trim()) params = params.set('actionType', query.actionType.trim());
    if (query.search?.trim()) params = params.set('search', query.search.trim());
    return this.http.get<ApiResponse<PagedResult<PlatformAuditLog>>>(`${this.baseUrl}/audit-logs`, { params });
  }

  getWarehouseStock(query?: { organizationId?: number | null; search?: string }): Observable<ApiResponse<PlatformWarehouseStock[]>> {
    let params = new HttpParams();
    if (query?.organizationId) params = params.set('organizationId', String(query.organizationId));
    if (query?.search?.trim()) params = params.set('search', query.search.trim());
    return this.http.get<ApiResponse<PlatformWarehouseStock[]>>(`${this.baseUrl}/warehouse-stock`, { params });
  }
}
