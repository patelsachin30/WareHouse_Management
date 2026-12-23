import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../models/api-response.model';
import { LookupItem, PagedResult } from '../models/master.model';
import {
  CreateUserRequest,
  UpdateUserRequest,
  UpdateUserStatusRequest,
  UserListItem
} from '../models/user.model';

@Injectable({
  providedIn: 'root'
})
export class UserService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiBaseUrl}/users`;

  getUsers(search?: string): Observable<ApiResponse<UserListItem[]>> {
    let params = new HttpParams();
    if (search && search.trim()) {
      params = params.set('search', search.trim());
    }
    return this.http.get<ApiResponse<UserListItem[]>>(this.baseUrl, { params });
  }

  getPagedUsers(
    search?: string,
    isActive?: boolean | null,
    page = 1,
    pageSize = 10
  ): Observable<ApiResponse<PagedResult<UserListItem>>> {
    let params = new HttpParams().set('page', String(page)).set('pageSize', String(pageSize));
    if (search?.trim()) params = params.set('search', search.trim());
    if (isActive !== null && isActive !== undefined) {
      params = params.set('isActive', String(isActive));
    }
    return this.http.get<ApiResponse<PagedResult<UserListItem>>>(`${this.baseUrl}/paged`, { params });
  }

  getLookup(): Observable<ApiResponse<LookupItem[]>> {
    return this.http.get<ApiResponse<LookupItem[]>>(`${this.baseUrl}/lookup`);
  }

  createUser(payload: CreateUserRequest): Observable<ApiResponse<UserListItem>> {
    return this.http.post<ApiResponse<UserListItem>>(this.baseUrl, payload);
  }

  updateUser(userId: number, payload: UpdateUserRequest): Observable<ApiResponse<UserListItem>> {
    return this.http.put<ApiResponse<UserListItem>>(`${this.baseUrl}/${userId}`, payload);
  }

  updateStatus(
    userId: number,
    payload: UpdateUserStatusRequest
  ): Observable<ApiResponse<UserListItem>> {
    return this.http.patch<ApiResponse<UserListItem>>(`${this.baseUrl}/${userId}/status`, payload);
  }

  resetPassword(userId: number, newPassword: string): Observable<ApiResponse<null>> {
    return this.http.post<ApiResponse<null>>(`${this.baseUrl}/${userId}/reset-password`, {
      newPassword
    });
  }
}
