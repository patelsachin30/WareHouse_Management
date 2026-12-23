export interface RoleDto {
  roleId: number;
  organizationId: number;
  roleCode: string;
  roleName: string;
  description?: string | null;
  isSystemRole: boolean;
  isActive: boolean;
  userCount: number;
  createdOn: string;
}

export interface CreateRoleRequest {
  roleCode: string;
  roleName: string;
  description?: string | null;
}

export interface RolePermissionDto {
  rolePermissionId?: number;
  roleId?: number;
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
