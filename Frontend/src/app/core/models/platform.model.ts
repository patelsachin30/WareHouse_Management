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
  subscriptionPlan: 'TRIAL' | 'STARTER' | 'PROFESSIONAL' | 'ENTERPRISE';
  subscriptionStatus: 'ACTIVE' | 'SUSPENDED' | 'EXPIRED' | 'CANCELLED';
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
  subscriptionPlan: 'TRIAL' | 'STARTER' | 'PROFESSIONAL' | 'ENTERPRISE';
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
  subscriptionPlan: 'TRIAL' | 'STARTER' | 'PROFESSIONAL' | 'ENTERPRISE';
  subscriptionStatus: 'ACTIVE' | 'SUSPENDED' | 'EXPIRED' | 'CANCELLED';
  maxWarehouses: number;
  isActive: boolean;
}
