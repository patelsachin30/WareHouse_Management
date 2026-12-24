import { CommonModule, DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import {
  AfterViewInit,
  Component,
  ElementRef,
  OnDestroy,
  OnInit,
  ViewChild,
  inject,
  signal
} from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Chart, registerables } from 'chart.js';
import {
  DashboardCharts,
  DashboardOverview,
  DashboardSummary
} from '../../core/models/dashboard.model';
import { AuthService } from '../../core/services/auth.service';
import { DashboardService } from '../../core/services/dashboard.service';

Chart.register(...registerables);

interface KpiCard {
  label: string;
  value: string;
  unit?: string;
  icon: string;
  tone: 'green' | 'blue' | 'amber' | 'teal' | 'indigo' | 'rose' | 'slate';
}

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [
    CommonModule,
    DecimalPipe,
    MatCardModule,
    MatButtonModule,
    MatIconModule,
    MatProgressBarModule
  ],
  templateUrl: './dashboard.component.html',
  styleUrl: './dashboard.component.scss'
})
export class DashboardComponent implements OnInit, AfterViewInit, OnDestroy {
  private readonly dashboardService = inject(DashboardService);
  protected readonly authService = inject(AuthService);

  @ViewChild('commodityCanvas') private commodityCanvas?: ElementRef<HTMLCanvasElement>;
  @ViewChild('flowCanvas') private flowCanvas?: ElementRef<HTMLCanvasElement>;
  @ViewChild('capacityCanvas') private capacityCanvas?: ElementRef<HTMLCanvasElement>;

  private commodityChart?: Chart;
  private flowChart?: Chart;
  private capacityChart?: Chart;
  private viewReady = false;
  private chartTimer: ReturnType<typeof setTimeout> | null = null;

  protected readonly isLoading = signal(true);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly overview = signal<DashboardOverview | null>(null);

  protected readonly skeletonCards = [1, 2, 3, 4, 5, 6, 7, 8];

  ngOnInit(): void {
    this.loadDashboard();
  }

  ngAfterViewInit(): void {
    this.viewReady = true;
    const charts = this.overview()?.charts;
    if (charts) {
      this.chartTimer = setTimeout(() => this.renderCharts(charts));
    }
  }

  ngOnDestroy(): void {
    if (this.chartTimer) {
      clearTimeout(this.chartTimer);
      this.chartTimer = null;
    }
    this.destroyCharts();
  }

  protected loadDashboard(): void {
    this.isLoading.set(true);
    this.errorMessage.set(null);

    this.dashboardService.getOverview().subscribe({
      next: (res) => {
        this.isLoading.set(false);
        this.overview.set(res.data);
        if (this.viewReady && res.data?.charts) {
          if (this.chartTimer) clearTimeout(this.chartTimer);
          this.chartTimer = setTimeout(() => this.renderCharts(res.data!.charts));
        }
      },
      error: (err: HttpErrorResponse) => {
        this.isLoading.set(false);
        this.destroyCharts();
        this.overview.set(null);
        if (err.status === 0) {
          this.errorMessage.set('Cannot reach backend API. Verify the API server is running.');
        } else if (err.status === 503) {
          this.errorMessage.set(
            err.error?.message ||
              'PostgreSQL database is unavailable. Start PostgreSQL and run Database/run_all.sql.'
          );
        } else {
          this.errorMessage.set(err.error?.message || 'Failed to load dashboard metrics.');
        }
      }
    });
  }

  protected buildKpiCards(summary: DashboardSummary): KpiCard[] {
    return [
      {
        label: 'Total Traders',
        value: this.formatInt(summary.totalTraders),
        icon: 'groups',
        tone: 'blue'
      },
      {
        label: 'Total Warehouses',
        value: this.formatInt(summary.totalWarehouses),
        icon: 'warehouse',
        tone: 'indigo'
      },
      {
        label: 'Total Grain Stock',
        value: this.formatDecimal(summary.totalGrainStockQuintals, 3),
        unit: 'Qtl',
        icon: 'grain',
        tone: 'green'
      },
      {
        label: "Today's Inward",
        value: this.formatDecimal(summary.todaysInwardQuintals, 3),
        unit: 'Qtl',
        icon: 'south_west',
        tone: 'teal'
      },
      {
        label: "Today's Outward",
        value: this.formatDecimal(summary.todaysOutwardQuintals, 3),
        unit: 'Qtl',
        icon: 'north_east',
        tone: 'amber'
      },
      {
        label: 'Active Lots',
        value: this.formatInt(summary.activeLots),
        icon: 'inventory_2',
        tone: 'slate'
      },
      {
        label: 'Pending Receipts',
        value: this.formatInt(summary.pendingWarehouseReceipts),
        icon: 'receipt_long',
        tone: 'amber'
      },
      {
        label: 'Outstanding Charges',
        value: `₹${this.formatDecimal(summary.outstandingStorageCharges, 2)}`,
        icon: 'account_balance_wallet',
        tone: 'rose'
      }
    ];
  }

  protected hasAnyStockData(charts: DashboardCharts): boolean {
    return charts.stockByCommodity.length > 0;
  }

  protected hasAnyFlowData(charts: DashboardCharts): boolean {
    return charts.monthlyFlow.some((m) => m.inwardQuintals > 0 || m.outwardQuintals > 0);
  }

  protected hasAnyCapacityData(charts: DashboardCharts): boolean {
    return charts.warehouseCapacity.length > 0;
  }

  protected isOrgCompletelyEmpty(summary: DashboardSummary): boolean {
    return (
      summary.totalTraders === 0 &&
      summary.totalWarehouses === 0 &&
      summary.totalGrainStockQuintals === 0 &&
      summary.activeLots === 0
    );
  }

  private renderCharts(charts: DashboardCharts): void {
    this.destroyCharts();

    if (this.commodityCanvas?.nativeElement && this.hasAnyStockData(charts)) {
      this.commodityChart = new Chart(this.commodityCanvas.nativeElement, {
        type: 'doughnut',
        data: {
          labels: charts.stockByCommodity.map((x) => x.grainName),
          datasets: [
            {
              data: charts.stockByCommodity.map((x) => x.stockQuintals),
              backgroundColor: ['#166534', '#d97706', '#2563eb', '#0d9488', '#7c3aed', '#dc2626'],
              borderWidth: 2,
              borderColor: '#ffffff'
            }
          ]
        },
        options: {
          responsive: true,
          maintainAspectRatio: false,
          cutout: '62%',
          plugins: {
            legend: { position: 'bottom' },
            tooltip: {
              callbacks: {
                label: (ctx) => `${ctx.label}: ${Number(ctx.parsed).toLocaleString('en-IN', { maximumFractionDigits: 3 })} Qtl`
              }
            }
          }
        }
      });
    }

    if (this.flowCanvas?.nativeElement && this.hasAnyFlowData(charts)) {
      this.flowChart = new Chart(this.flowCanvas.nativeElement, {
        type: 'bar',
        data: {
          labels: charts.monthlyFlow.map((x) => x.monthLabel),
          datasets: [
            {
              label: 'Inward (Qtl)',
              data: charts.monthlyFlow.map((x) => x.inwardQuintals),
              backgroundColor: '#16a34a',
              borderRadius: 6
            },
            {
              label: 'Outward (Qtl)',
              data: charts.monthlyFlow.map((x) => x.outwardQuintals),
              backgroundColor: '#f59e0b',
              borderRadius: 6
            }
          ]
        },
        options: {
          responsive: true,
          maintainAspectRatio: false,
          plugins: {
            legend: { position: 'top' }
          },
          scales: {
            y: { beginAtZero: true }
          }
        }
      });
    }

    if (this.capacityCanvas?.nativeElement && this.hasAnyCapacityData(charts)) {
      this.capacityChart = new Chart(this.capacityCanvas.nativeElement, {
        type: 'bar',
        data: {
          labels: charts.warehouseCapacity.map((x) => x.warehouseName),
          datasets: [
            {
              label: 'Occupied (Qtl)',
              data: charts.warehouseCapacity.map((x) => x.occupiedQuintals),
              backgroundColor: '#166534',
              borderRadius: 6
            },
            {
              label: 'Total Capacity (Qtl)',
              data: charts.warehouseCapacity.map((x) => x.totalCapacityQuintals),
              backgroundColor: '#cbd5e1',
              borderRadius: 6
            }
          ]
        },
        options: {
          indexAxis: 'y',
          responsive: true,
          maintainAspectRatio: false,
          plugins: {
            legend: { position: 'top' }
          },
          scales: {
            x: { beginAtZero: true }
          }
        }
      });
    }
  }

  private destroyCharts(): void {
    this.commodityChart?.destroy();
    this.flowChart?.destroy();
    this.capacityChart?.destroy();
    this.commodityChart = undefined;
    this.flowChart = undefined;
    this.capacityChart = undefined;
  }

  private formatInt(value: number): string {
    return value.toLocaleString('en-IN');
  }

  private formatDecimal(value: number, fractionDigits: number): string {
    return value.toLocaleString('en-IN', {
      minimumFractionDigits: fractionDigits,
      maximumFractionDigits: fractionDigits
    });
  }
}
