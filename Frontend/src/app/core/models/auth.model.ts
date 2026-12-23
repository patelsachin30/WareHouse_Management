export interface PermissionSummary {
  moduleCode: string;
  moduleName: string;
  canView: boolean;
  canCreate: boolean;
  canEdit: boolean;
  canDelete: boolean;
  canApprove: boolean;
  canCancel: boolean;
  canExport: boolean;
}

export interface AuthenticatedUser {
  userId: number;
  organizationId: number;
  organizationCode: string;
  organizationName: string;
  roleId: number;
  roleCode: string;
  roleName: string;
  username: string;
  email: string;
  fullName: string;
  mobileNo: string;
  lastLoginOn?: string | null;
  permissions: PermissionSummary[];
}

export interface LoginRequest {
  organizationCode: string;
  emailOrUsername: string;
  password: string;
}

export interface LoginResponse {
  accessToken: string;
  tokenType: string;
  expiresAtUtc: string;
  user: AuthenticatedUser;
}

export interface ForgotPasswordRequest {
  organizationCode: string;
  email: string;
}

export interface ForgotPasswordResponse {
  message: string;
}

export interface ChangePasswordRequest {
  currentPassword: string;
  newPassword: string;
}
