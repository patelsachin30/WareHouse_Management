import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../models/api-response.model';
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
