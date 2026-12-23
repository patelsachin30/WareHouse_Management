export interface PagedResult<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
}

export interface LookupItem {
  id: number;
  code: string;
  name: string;
  parentId?: number | null;
}

export interface UnitDto {
  unitId: number;
  unitCode: string;
  unitName: string;
  unitCategory: 'WEIGHT' | 'COUNT' | 'VOLUME';
  baseFactorKg: number;
  decimalPlaces: number;
  isBaseUnit: boolean;
  isActive: boolean;
  createdOn: string;
}

export interface GrainDto {
  grainId: number;
  grainCode: string;
  grainName: string;
  varietyName?: string | null;
  hsnCode?: string | null;
  defaultUnitId: number;
  defaultUnitCode: string;
  defaultUnitName: string;
  standardBagWeight: number;
  maxAllowedMoisturePct: number;
  maxForeignMatterPct: number;
  maxDamagedGrainPct: number;
  defaultMonthlyRate: number;
  gstPct: number;
  shelfLifeDays: number;
  isActive: boolean;
}

export interface WarehouseDto {
  warehouseId: number;
  warehouseCode: string;
  warehouseName: string;
  wdraRegNo?: string | null;
  licenseValidTill?: string | null;
  managerUserId?: number | null;
  managerName?: string | null;
  contactPhone?: string | null;
  addressLine1: string;
  addressLine2?: string | null;
  city: string;
  district?: string | null;
  state: string;
  pincode: string;
  totalCapacity: number;
  capacityUnitId: number;
  capacityUnitCode: string;
  godownCount: number;
  isActive: boolean;
}

export interface GodownDto {
  godownId: number;
  warehouseId: number;
  warehouseName: string;
  godownCode: string;
  godownName: string;
  godownType: 'COVERED' | 'OPEN_PLINTH' | 'SILO' | 'COLD_STORAGE';
  lengthFt?: number | null;
  widthFt?: number | null;
  heightFt?: number | null;
  totalCapacity: number;
  occupiedCapacity: number;
  capacityUnitId: number;
  capacityUnitCode: string;
  isFumigated: boolean;
  lastFumigationDate?: string | null;
  stackCount: number;
  isActive: boolean;
}

export interface StackDto {
  stackId: number;
  warehouseId: number;
  warehouseName: string;
  godownId: number;
  godownName: string;
  stackCode: string;
  stackName: string;
  rowNo?: string | null;
  columnNo?: string | null;
  maxBags: number;
  maxWeight: number;
  currentBags: number;
  currentWeight: number;
  capacityUnitId: number;
  capacityUnitCode: string;
  stackStatus: 'EMPTY' | 'PARTIAL' | 'FULL' | 'BLOCKED' | 'FUMIGATION';
  isActive: boolean;
}

export interface TraderDto {
  traderId: number;
  traderCode: string;
  traderType: 'TRADER' | 'FARMER' | 'FPO' | 'MILLER' | 'CORPORATE';
  businessName: string;
  contactPerson: string;
  mobileNo: string;
  alternateMobile?: string | null;
  email?: string | null;
  gstin?: string | null;
  pan?: string | null;
  mandiLicenseNo?: string | null;
  aadhaarLast4?: string | null;
  addressLine1: string;
  city: string;
  district?: string | null;
  state: string;
  pincode: string;
  bankName?: string | null;
  bankAccountNo?: string | null;
  bankIfsc?: string | null;
  creditLimit: number;
  openingBalance: number;
  currentBalance: number;
  kycStatus: 'PENDING' | 'VERIFIED' | 'REJECTED';
  approvalStatus: string;
  isActive: boolean;
}
