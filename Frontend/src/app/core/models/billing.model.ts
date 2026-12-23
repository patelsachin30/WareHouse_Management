export interface BillingRateConfigDto {
  rateConfigId: number;
  configCode: string;
  configName: string;
  chargeType: string;
  rateMethod: string;
  rateAmount: number;
  minBillDays: number;
  prorateDaily: boolean;
  daysInMonthBasis: number;
  defaultCgstPct: number;
  defaultSgstPct: number;
  defaultIgstPct: number;
  isActive: boolean;
}

export interface ChargeCalculationPreview {
  rateMethod: string;
  actualDays: number;
  effectiveDays: number;
  billableUnits: number;
  ratePerUnit: number;
  baseAmount: number;
  discountAmount: number;
  taxableAmount: number;
  taxAmount: number;
  totalAmount: number;
  calculationFormula: string;
}

export interface StorageChargeDto {
  chargeId: number;
  chargeNo: string;
  warehouseId: number;
  warehouseName: string;
  traderId: number;
  traderName: string;
  lotId: number;
  lotNo: string;
  grainName: string;
  chargeType: string;
  billingFrom: string;
  billingTo: string;
  billingDays: number;
  billableWeight: number;
  unitCode: string;
  totalAmount: number;
  paidAmount: number;
  balanceAmount: number;
  dueDate?: string | null;
  chargeStatus: string;
  isCancelled: boolean;
}

export interface PaymentDto {
  paymentId: number;
  paymentNo: string;
  paymentDate: string;
  warehouseName: string;
  traderName: string;
  chargeNo?: string | null;
  paymentType: string;
  paymentMode: string;
  referenceNo?: string | null;
  paymentAmount: number;
  allocatedAmount: number;
  unallocatedAmount: number;
  paymentStatus: string;
}

export interface TraderLedgerEntryDto {
  traderLedgerId: number;
  entryNo: string;
  entryDate: string;
  warehouseName: string;
  traderName: string;
  sourceType: string;
  entryType: string;
  debitAmount: number;
  creditAmount: number;
  runningBalance: number;
  narration: string;
}

export interface TraderOutstandingSummaryDto {
  traderId: number;
  traderCode: string;
  traderName: string;
  totalBilled: number;
  totalPaid: number;
  outstandingBalance: number;
  openInvoices: number;
}
