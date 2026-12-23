import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../models/api-response.model';
import { CreateRoleRequest, RoleDto, RolePermissionDto } from '../models/role.model';

@Injectable({
  providedIn: 'root'
})
export class RoleService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiBaseUrl}/roles`;

  getRoles(): Observable<ApiResponse<RoleDto[]>> {
    return this.http.get<ApiResponse<RoleDto[]>>(this.baseUrl);
  }

  createRole(payload: CreateRoleRequest): Observable<ApiResponse<RoleDto>> {
    return this.http.post<ApiResponse<RoleDto>>(this.baseUrl, payload);
  }

  getPermissions(roleId: number): Observable<ApiResponse<RolePermissionDto[]>> {
    return this.http.get<ApiResponse<RolePermissionDto[]>>(`${this.baseUrl}/${roleId}/permissions`);
  }

  savePermissions(
    roleId: number,
    permissions: RolePermissionDto[]
  ): Observable<ApiResponse<RolePermissionDto[]>> {
    return this.http.put<ApiResponse<RolePermissionDto[]>>(
      `${this.baseUrl}/${roleId}/permissions`,
      { permissions }
    );
  }
}
