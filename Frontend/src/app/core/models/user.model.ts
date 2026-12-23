export interface UserListItem {
  userId: number;
  organizationId: number;
  roleId: number;
  roleCode: string;
  roleName: string;
  username: string;
  email: string;
  mobileNo: string;
  fullName: string;
  isLocked: boolean;
  isActive: boolean;
  lastLoginOn?: string | null;
  createdOn: string;
}

export interface CreateUserRequest {
  roleId: number;
  username: string;
  email: string;
  mobileNo: string;
  fullName: string;
  password: string;
}

export interface UpdateUserRequest {
  roleId: number;
  email: string;
  mobileNo: string;
  fullName: string;
}

export interface UpdateUserStatusRequest {
  isActive: boolean;
  unlockAccount: boolean;
}
