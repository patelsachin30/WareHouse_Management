export interface DashboardSummary {
  totalTraders: number;
  totalWarehouses: number;
  totalGrainStockQuintals: number;
  todaysInwardQuintals: number;
  todaysOutwardQuintals: number;
  activeLots: number;
  pendingWarehouseReceipts: number;
  outstandingStorageCharges: number;
  generatedAtUtc: string;
}

export interface CommodityStockChartItem {
  grainName: string;
  stockQuintals: number;
  lotCount: number;
}

export interface MonthlyFlowChartItem {
  monthLabel: string;
  inwardQuintals: number;
  outwardQuintals: number;
}

export interface WarehouseCapacityChartItem {
  warehouseName: string;
  occupiedQuintals: number;
  totalCapacityQuintals: number;
  utilizationPct: number;
}

export interface DashboardCharts {
  stockByCommodity: CommodityStockChartItem[];
  monthlyFlow: MonthlyFlowChartItem[];
  warehouseCapacity: WarehouseCapacityChartItem[];
}

export interface DashboardOverview {
  summary: DashboardSummary;
  charts: DashboardCharts;
}
