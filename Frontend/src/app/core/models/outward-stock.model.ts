export interface StockSummaryItem {
  groupKey: string;
  groupName: string;
  secondaryInfo?: string | null;
  locationInfo?: string | null;
  lotCount: number;
  totalBags: number;
  availableWeight: number;
  quantityQuintals: number;
  capacityQuintals?: number | null;
  utilizationPct?: number | null;
  status?: string | null;
}

export interface StockLedgerEntry {
  stockLedgerId: number;
  entryNo: string;
  movementDate: string;
  warehouseName: string;
  godownName: string;
  stackCode: string;
  traderName: string;
  grainName: string;
  lotNo: string;
  unitCode: string;
  sourceType: string;
  movementType: string;
  bagsIn: number;
  bagsOut: number;
  weightIn: number;
  weightOut: number;
  balanceBags: number;
  balanceWeight: number;
  remarks?: string | null;
  createdByName?: string | null;
}

export interface AvailableLotAllocation {
  lotId: number;
  lotNo: string;
  allocationId: number;
  warehouseId: number;
  warehouseName: string;
  godownId: number;
  godownName: string;
  stackId: number;
  stackCode: string;
  stackName: string;
  grainName: string;
  unitCode: string;
  availableBags: number;
  availableWeight: number;
}

export interface OutwardDetailDto {
  outwardDetailId: number;
  lotNo: string;
  godownName: string;
  stackCode: string;
  grainName: string;
  requestedBags: number;
  releasedBags: number;
  requestedWeight: number;
  releasedWeight: number;
  lineStatus: string;
}

export interface GatePassDto {
  gatePassId: number;
  gatePassNo: string;
  vehicleNo: string;
  issuedOn: string;
  securityGuardName?: string | null;
  gatePassStatus: string;
}

export interface OutwardDto {
  outwardId: number;
  outwardNo: string;
  outwardDate: string;
  warehouseId: number;
  warehouseName: string;
  traderId: number;
  traderName: string;
  receiptNo?: string | null;
  releaseType: string;
  vehicleNo: string;
  driverName?: string | null;
  driverMobile?: string | null;
  totalBags: number;
  totalNetWeight: number;
  unitCode: string;
  outwardStatus: string;
  approvalStatus: string;
  isCancelled: boolean;
  cancellationReason?: string | null;
  lotSummary?: string | null;
  gatePassNo?: string | null;
  details: OutwardDetailDto[];
  gatePass?: GatePassDto | null;
}
