export interface InwardWeighmentDto {
  weighmentId?: number;
  slipNo?: string;
  inwardId?: number;
  weighmentStage: 'GROSS' | 'TARE' | 'NET_FINAL' | 'REWEIGH';
  weighbridgeName?: string | null;
  weighbridgeTicketNo?: string | null;
  grossWeight: number;
  tareWeight: number;
  bagCount: number;
  gunnyTareWeight: number;
  moistureDeductionWeight: number;
  otherDeductionWeight: number;
  netWeight?: number;
  unitId?: number;
  unitCode?: string;
  weighedOn?: string;
  remarks?: string | null;
  isCancelled?: boolean;
}

export interface InwardDto {
  inwardId: number;
  organizationId: number;
  inwardNo: string;
  inwardDate: string;
  warehouseId: number;
  warehouseName: string;
  traderId: number;
  traderName: string;
  grainId: number;
  grainName: string;
  unitId: number;
  unitCode: string;
  vehicleNo: string;
  vehicleType?: string | null;
  driverName?: string | null;
  driverMobile?: string | null;
  challanNo?: string | null;
  challanDate?: string | null;
  mandiReceiptNo?: string | null;
  declaredBags: number;
  declaredWeight: number;
  grossWeight: number;
  tareWeight: number;
  actualBags: number;
  actualNetWeight: number;
  gateInTime?: string | null;
  gateOutTime?: string | null;
  remarks?: string | null;
  inwardStatus: string;
  approvalStatus: string;
  isCancelled: boolean;
  cancellationReason?: string | null;
  readyForLotCreation: boolean;
  weighmentCount: number;
  lotCount: number;
  lottedWeight: number;
  remainingWeightForLots: number;
  createdOn: string;
  modifiedOn?: string | null;
  weighments: InwardWeighmentDto[];
}

export interface SaveInwardRequest {
  inwardDate: string;
  gateInTime?: string | null;
  warehouseId: number;
  traderId: number;
  grainId: number;
  unitId: number;
  vehicleNo: string;
  vehicleType?: string | null;
  driverName?: string | null;
  driverMobile?: string | null;
  challanNo?: string | null;
  challanDate?: string | null;
  mandiReceiptNo?: string | null;
  declaredBags: number;
  declaredWeight: number;
  grossWeight: number;
  tareWeight: number;
  bagCount: number;
  remarks?: string | null;
  submit: boolean;
  weighments: InwardWeighmentDto[];
}

export interface InwardFilterParams {
  search?: string;
  traderId?: number | null;
  warehouseId?: number | null;
  vehicleNo?: string;
  fromDate?: string;
  toDate?: string;
  status?: string;
  page?: number;
  pageSize?: number;
}
