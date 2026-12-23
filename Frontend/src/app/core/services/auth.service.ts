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

@Injectable({
  providedIn: 'root'
})
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly baseUrl = `${environment.apiBaseUrl}/auth`;

  private readonly _token = signal<string | null>(this.readStoredToken());
  private readonly _user = signal<AuthenticatedUser | null>(this.readStoredUser());

  readonly token = this._token.asReadonly();
  readonly currentUser = this._user.asReadonly();
  readonly isAuthenticated = computed(() => {
    const token = this._token();
    if (!token) {
      return false;
    }
    const expiry = localStorage.getItem(EXPIRY_STORAGE_KEY);
    if (!expiry) {
      return true;
    }
    return new Date(expiry).getTime() > Date.now();
  });

  readonly isAdmin = computed(() => {
    const role = this._user()?.roleCode?.toUpperCase();
    return role === 'SUPER_ADMIN' || role === 'WAREHOUSE_ADMIN';
  });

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
  }

  private readStoredToken(): string | null {
    const token = localStorage.getItem(TOKEN_STORAGE_KEY);
    const expiry = localStorage.getItem(EXPIRY_STORAGE_KEY);
    if (!token) {
      return null;
    }
    if (expiry && new Date(expiry).getTime() <= Date.now()) {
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
