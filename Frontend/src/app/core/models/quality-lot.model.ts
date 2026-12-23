export interface QualityTestDto {
  qualityTestId: number;
  organizationId: number;
  testNo: string;
  inwardId: number;
  inwardNo: string;
  lotId?: number | null;
  lotNo?: string | null;
  grainId: number;
  grainName: string;
  unitId: number;
  unitCode: string;
  sampleCode?: string | null;
  sampleWeight: number;
  moisturePct: number;
  foreignMatterPct: number;
  damagedGrainPct: number;
  brokenGrainPct: number;
  weevilledGrainPct: number;
  shrivelledPct: number;
  oilContentPct?: number | null;
  odourStatus: string;
  liveInfestation: boolean;
  gradeCode: string;
  testResult: string;
  inspectorName?: string | null;
  testedOn: string;
  remarks?: string | null;
  approvalStatus: string;
  isCancelled: boolean;
  createdOn: string;
}

export interface SaveQualityTestRequest {
  inwardId: number;
  lotId?: number | null;
  sampleCode?: string | null;
  sampleWeight: number;
  moisturePct: number;
  foreignMatterPct: number;
  damagedGrainPct: number;
  brokenGrainPct: number;
  weevilledGrainPct: number;
  shrivelledPct: number;
  oilContentPct?: number | null;
  odourStatus: string;
  liveInfestation: boolean;
  gradeCode: string;
  testResult: string;
  inspectorName: string;
  inspectionDate: string;
  remarks?: string | null;
}

export interface LotAllocationDto {
  allocationId: number;
  lotId: number;
  lotNo: string;
  warehouseId: number;
  warehouseName: string;
  godownId: number;
  godownName: string;
  stackId: number;
  stackCode: string;
  stackName: string;
  allocationSeq: number;
  unitId: number;
  unitCode: string;
  allocatedBags: number;
  allocatedWeight: number;
  releasedBags: number;
  releasedWeight: number;
  availableBags: number;
  availableWeight: number;
  allocationDate: string;
  allocationStatus: string;
  isCancelled: boolean;
  cancellationReason?: string | null;
  createdOn: string;
}

export interface LotDto {
  lotId: number;
  organizationId: number;
  lotNo: string;
  inwardId: number;
  inwardNo: string;
  warehouseId: number;
  warehouseName: string;
  traderId: number;
  traderName: string;
  grainId: number;
  grainName: string;
  unitId: number;
  unitCode: string;
  cropYear?: string | null;
  gradeCode: string;
  bagType: string;
  moisturePct: number;
  initialBags: number;
  initialWeight: number;
  netDryWeight: number;
  allocatedBags: number;
  allocatedWeight: number;
  unallocatedBags: number;
  unallocatedWeight: number;
  releasedBags: number;
  releasedWeight: number;
  shrinkageWeight: number;
  availableBags: number;
  availableWeight: number;
  monthlyStorageRate: number;
  declaredRatePerUnit: number;
  depositDate: string;
  expectedReleaseDate?: string | null;
  lotStatus: string;
  approvalStatus: string;
  isCancelled: boolean;
  cancellationReason?: string | null;
  allocationCount: number;
  stackSummary?: string | null;
  createdOn: string;
  allocations: LotAllocationDto[];
  qualityTests: QualityTestDto[];
}

export interface CreateLotAllocationItem {
  godownId: number;
  stackId: number;
  allocatedBags: number;
  allocatedWeight: number;
  allocationDate: string;
}

export interface CreateLotRequest {
  inwardId: number;
  customLotNo?: string | null;
  cropYear?: string | null;
  gradeCode: string;
  bagType: string;
  moisturePct: number;
  initialBags: number;
  initialWeight: number;
  monthlyStorageRate: number;
  declaredRatePerUnit: number;
  depositDate: string;
  expectedReleaseDate?: string | null;
  allocations: CreateLotAllocationItem[];
}

export interface LotFilterParams {
  traderId?: number | null;
  grainId?: number | null;
  warehouseId?: number | null;
  godownId?: number | null;
  stackId?: number | null;
  lotNo?: string;
  fromDate?: string;
  toDate?: string;
  status?: string;
  page?: number;
  pageSize?: number;
}
