export interface PlatformSummary {
  totalOrganizations: number;
  activeOrganizations: number;
  suspendedOrganizations: number;
  totalWarehouses: number;
  totalUsers: number;
}

export interface PlatformOrganization {
  organizationId: number;
  organizationCode: string;
  organizationName: string;
  legalName: string;
  gstin?: string | null;
  pan?: string | null;
  wdraLicenseNo?: string | null;
  email: string;
  phone: string;
  addressLine1: string;
  addressLine2?: string | null;
  city: string;
  state: string;
  pincode: string;
  subscriptionPlan: string;
  subscriptionStatus: 'ACTIVE' | 'SUSPENDED' | 'EXPIRED' | 'CANCELLED';
  subscriptionExpiresOn?: string | null;
  maxWarehouses: number;
  isActive: boolean;
  warehouseCount: number;
  userCount: number;
  primaryAdminEmail?: string | null;
  primaryAdminUsername?: string | null;
  createdOn: string;
  modifiedOn?: string | null;
}

export interface OnboardOrganizationPayload {
  organizationCode: string;
  organizationName: string;
  legalName: string;
  gstin?: string | null;
  pan?: string | null;
  wdraLicenseNo?: string | null;
  email: string;
  phone: string;
  addressLine1: string;
  addressLine2?: string | null;
  city: string;
  state: string;
  pincode: string;
  subscriptionPlan: string;
  subscriptionExpiresOn?: string | null;
  maxWarehouses: number;
  adminFullName: string;
  adminUsername: string;
  adminEmail: string;
  adminMobileNo: string;
  adminPassword: string;
}

export interface UpdateOrganizationPlanPayload {
  organizationName: string;
  legalName: string;
  email: string;
  phone: string;
  subscriptionPlan: string;
  subscriptionStatus: 'ACTIVE' | 'SUSPENDED' | 'EXPIRED' | 'CANCELLED';
  subscriptionExpiresOn?: string | null;
  maxWarehouses: number;
  isActive: boolean;
}

export interface SubscriptionPlan {
  planId: number;
  planCode: string;
  planName: string;
  description?: string | null;
  defaultMaxWarehouses: number;
  monthlyPrice: number;
  annualPrice: number;
  durationDays: number;
  isActive: boolean;
  organizationCount: number;
  createdOn: string;
  modifiedOn?: string | null;
}

export interface SaveSubscriptionPlanPayload {
  planCode: string;
  planName: string;
  description?: string | null;
  defaultMaxWarehouses: number;
  monthlyPrice: number;
  annualPrice: number;
  durationDays: number;
  isActive: boolean;
}

export interface PlatformAuditLog {
  auditId: number;
  actionType: string;
  targetType: string;
  targetId?: number | null;
  targetCode?: string | null;
  details: string;
  performedByUserId?: number | null;
  performedByEmail?: string | null;
  performedOn: string;
}

export interface PlatformWarehouseStock {
  organizationId: number;
  organizationCode: string;
  organizationName: string;
  warehouseId: number;
  warehouseCode: string;
  warehouseName: string;
  city: string;
  state: string;
  isActive: boolean;
  godownCount: number;
  stackCount: number;
  activeLotCount: number;
  totalCapacityQtl: number;
  occupiedStockQtl: number;
  availableCapacityQtl: number;
  utilizationPct: number;
}
