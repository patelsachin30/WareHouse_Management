import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, tap } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../models/api-response.model';
import {
  AuthenticatedUser,
  ForgotPasswordRequest,
  ForgotPasswordResponse,
  LoginRequest,
  LoginResponse
} from '../models/auth.model';

const TOKEN_STORAGE_KEY = 'grainstock_access_token';
const EXPIRY_STORAGE_KEY = 'grainstock_token_expiry';
const USER_STORAGE_KEY = 'grainstock_current_user';

export type PermissionActionKey =
  | 'canView'
  | 'canCreate'
  | 'canEdit'
  | 'canDelete'
  | 'canApprove'
  | 'canCancel'
  | 'canExport';

@Injectable({
  providedIn: 'root'
})
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly baseUrl = `${environment.apiBaseUrl}/auth`;
  private expiryTimer: ReturnType<typeof setTimeout> | null = null;

  private readonly _token = signal<string | null>(this.readStoredToken());
  private readonly _user = signal<AuthenticatedUser | null>(this.readStoredUser());

  readonly token = this._token.asReadonly();
  readonly currentUser = this._user.asReadonly();
  readonly isAuthenticated = computed(() => {
    const token = this._token();
    if (!token) {
      return false;
    }
    const expMs = this.resolveExpiryMs(token);
    return expMs === null ? false : expMs > Date.now();
  });

  readonly isPlatformAdmin = computed(() =>
    this._user()?.roleCode?.toUpperCase() === 'PLATFORM_ADMIN'
  );

  readonly isSuperAdmin = computed(() =>
    this._user()?.roleCode?.toUpperCase() === 'SUPER_ADMIN'
  );

  readonly isAdmin = computed(() => {
    const role = this._user()?.roleCode?.toUpperCase();
    return role === 'SUPER_ADMIN' || role === 'WAREHOUSE_ADMIN';
  });

  constructor() {
    const token = this._token();
    if (token) {
      this.scheduleAutoLogout(token);
    }
  }

  hasPermission(moduleCode: string, action: PermissionActionKey = 'canView'): boolean {
    const user = this._user();
    if (!user) {
      return false;
    }
    const role = user.roleCode?.toUpperCase();
    if (role === 'PLATFORM_ADMIN') {
      return false;
    }
    if (role === 'SUPER_ADMIN') {
      return true;
    }
    const target = moduleCode.trim().toUpperCase();
    const perm = user.permissions?.find((p) => p.moduleCode.toUpperCase() === target);
    return perm ? Boolean(perm[action]) : false;
  }

  login(payload: LoginRequest): Observable<ApiResponse<LoginResponse>> {
    return this.http.post<ApiResponse<LoginResponse>>(`${this.baseUrl}/login`, payload).pipe(
      tap((response) => {
        if (response.success && response.data) {
          this.setSession(response.data);
        }
      })
    );
  }

  forgotPassword(payload: ForgotPasswordRequest): Observable<ApiResponse<ForgotPasswordResponse>> {
    return this.http.post<ApiResponse<ForgotPasswordResponse>>(
      `${this.baseUrl}/forgot-password`,
      payload
    );
  }

  refreshProfile(): Observable<ApiResponse<AuthenticatedUser>> {
    return this.http.get<ApiResponse<AuthenticatedUser>>(`${this.baseUrl}/me`).pipe(
      tap((response) => {
        if (response.success && response.data) {
          this._user.set(response.data);
          localStorage.setItem(USER_STORAGE_KEY, JSON.stringify(response.data));
        }
      })
    );
  }

  logout(callApi = true): void {
    if (callApi && this._token()) {
      this.http.post(`${this.baseUrl}/logout`, {}).subscribe({ error: () => undefined });
    }
    this.clearSession();
    void this.router.navigate(['/login']);
  }

  clearSession(): void {
    if (this.expiryTimer) {
      clearTimeout(this.expiryTimer);
      this.expiryTimer = null;
    }
    localStorage.removeItem(TOKEN_STORAGE_KEY);
    localStorage.removeItem(EXPIRY_STORAGE_KEY);
    localStorage.removeItem(USER_STORAGE_KEY);
    this._token.set(null);
    this._user.set(null);
  }

  private setSession(data: LoginResponse): void {
    localStorage.setItem(TOKEN_STORAGE_KEY, data.accessToken);
    localStorage.setItem(EXPIRY_STORAGE_KEY, data.expiresAtUtc);
    localStorage.setItem(USER_STORAGE_KEY, JSON.stringify(data.user));
    this._token.set(data.accessToken);
    this._user.set(data.user);
    this.scheduleAutoLogout(data.accessToken);
  }

  private scheduleAutoLogout(token: string): void {
    if (this.expiryTimer) {
      clearTimeout(this.expiryTimer);
      this.expiryTimer = null;
    }
    const expMs = this.resolveExpiryMs(token);
    if (expMs === null) return;
    const delay = expMs - Date.now();
    if (delay <= 0) {
      this.clearSession();
      void this.router.navigate(['/login'], { queryParams: { reason: 'expired' } });
      return;
    }
    this.expiryTimer = setTimeout(() => {
      this.clearSession();
      void this.router.navigate(['/login'], { queryParams: { reason: 'expired' } });
    }, Math.min(delay, 2_147_483_647));
  }

  private resolveExpiryMs(token: string): number | null {
    const expiry = localStorage.getItem(EXPIRY_STORAGE_KEY);
    if (expiry) {
      const parsed = new Date(expiry).getTime();
      if (!Number.isNaN(parsed)) return parsed;
    }
    try {
      const parts = token.split('.');
      if (parts.length !== 3) return null;
      const payload = JSON.parse(atob(parts[1].replace(/-/g, '+').replace(/_/g, '/'))) as { exp?: number };
      return typeof payload.exp === 'number' ? payload.exp * 1000 : null;
    } catch {
      return null;
    }
  }

  private readStoredToken(): string | null {
    const token = localStorage.getItem(TOKEN_STORAGE_KEY);
    if (!token) {
      return null;
    }
    const expMs = this.resolveExpiryMs(token);
    if (expMs === null || expMs <= Date.now()) {
      localStorage.removeItem(TOKEN_STORAGE_KEY);
      localStorage.removeItem(EXPIRY_STORAGE_KEY);
      localStorage.removeItem(USER_STORAGE_KEY);
      return null;
    }
    return token;
  }

  private readStoredUser(): AuthenticatedUser | null {
    const raw = localStorage.getItem(USER_STORAGE_KEY);
    if (!raw) {
      return null;
    }
    try {
      return JSON.parse(raw) as AuthenticatedUser;
    } catch {
      return null;
    }
  }
}
