export interface ReceiptDetailDto {
  receiptDetailId: number;
  lotId: number;
  lotNo: string;
  grainId: number;
  grainName: string;
  unitId: number;
  unitCode: string;
  gradeCode: string;
  moisturePct: number;
  foreignMatterPct?: number | null;
  damagedGrainPct?: number | null;
  godownAndStack?: string | null;
  receiptBags: number;
  receiptWeight: number;
  quantityQuintals: number;
  releasedBags: number;
  releasedWeight: number;
  storageRatePerUnit: number;
  assessedValue: number;
  lineStatus: string;
}

export interface ReceiptAuditDto {
  auditId: number;
  actionType: string;
  previousStatus?: string | null;
  newStatus?: string | null;
  actionRemarks?: string | null;
  performedByName?: string | null;
  performedOn: string;
}

export interface WarehouseReceiptDto {
  receiptId: number;
  organizationName: string;
  receiptNo: string;
  receiptDate: string;
  receiptType: string;
  warehouseId: number;
  warehouseName: string;
  warehouseAddress?: string | null;
  traderId: number;
  traderName: string;
  traderMobile: string;
  validFrom: string;
  validUntil?: string | null;
  totalLots: number;
  totalBags: number;
  totalWeight: number;
  totalQuantityQuintals: number;
  unitCode: string;
  declaredValue: number;
  insuredValue: number;
  pledgeStatus: string;
  remarks?: string | null;
  receiptStatus: string;
  approvalStatus: string;
  isCancelled: boolean;
  cancellationReason?: string | null;
  lotSummary?: string | null;
  createdOn: string;
  details: ReceiptDetailDto[];
  auditHistory: ReceiptAuditDto[];
}

export interface EligibleLotForReceipt {
  lotId: number;
  lotNo: string;
  traderId: number;
  traderName: string;
  warehouseId: number;
  warehouseName: string;
  grainName: string;
  gradeCode: string;
  moisturePct: number;
  availableBags: number;
  availableWeight: number;
  quantityQuintals: number;
  unitCode: string;
  monthlyStorageRate: number;
  declaredRatePerUnit: number;
  godownAndStack?: string | null;
}

export interface CreateReceiptRequest {
  receiptDate: string;
  receiptType: string;
  validUntil?: string | null;
  insuredValue: number;
  insurancePolicyNo?: string | null;
  remarks?: string | null;
  lots: { lotId: number; expectedBags: number; expectedWeight: number }[];
}
