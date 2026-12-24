import { CommonModule, DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { LookupItem } from '../../core/models/master.model';
import { MasterService } from '../../core/services/master.service';
import { ReportDefinition, ReportService, ReportTableResult } from '../../core/services/report.service';

@Component({
  selector: 'app-reports',
  standalone: true,
  imports: [
    CommonModule, DatePipe, FormsModule,
    MatCardModule, MatButtonModule, MatIconModule, MatFormFieldModule,
    MatInputModule, MatSelectModule, MatPaginatorModule, MatProgressBarModule
  ],
  templateUrl: './reports.component.html',
  styleUrls: ['../../shared/styles/_master-page.scss', './reports.component.scss']
})
export class ReportsComponent implements OnInit {
  private readonly reportService = inject(ReportService);
  private readonly masterService = inject(MasterService);

  protected readonly catalog = signal<ReportDefinition[]>([]);
  protected readonly selectedReportKey = signal('daily-inward');
  protected readonly reportData = signal<ReportTableResult | null>(null);
  protected readonly traders = signal<LookupItem[]>([]);
  protected readonly warehouses = signal<LookupItem[]>([]);
  protected readonly grains = signal<LookupItem[]>([]);
  protected readonly isLoading = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected fromDate = '';
  protected toDate = '';
  protected traderId: number | null = null;
  protected warehouseId: number | null = null;
  protected grainId: number | null = null;
  protected page = 1;
  protected pageSize = 20;

  ngOnInit(): void {
    this.masterService.getLookup('traders').subscribe({ next: (r) => this.traders.set(r.data || []), error: () => undefined });
    this.masterService.getLookup('warehouses').subscribe({ next: (r) => this.warehouses.set(r.data || []), error: () => undefined });
    this.masterService.getLookup('grains').subscribe({ next: (r) => this.grains.set(r.data || []), error: () => undefined });

    this.reportService.getCatalog().subscribe({
      next: (res) => {
        const list = res.data || [];
        this.catalog.set(list);
        if (list.length > 0) {
          this.selectedReportKey.set(list[0].reportKey);
          this.runReport();
        }
      },
      error: (err: HttpErrorResponse) => this.errorMessage.set(err.error?.message || 'Unable to load reports catalog.')
    });
  }

  protected selectReport(key: string): void {
    this.selectedReportKey.set(key);
    this.page = 1;
    this.runReport();
  }

  protected runReport(): void {
    this.isLoading.set(true);
    this.errorMessage.set(null);
    this.reportService.runReport(this.selectedReportKey(), this.currentFilter()).subscribe({
      next: (res) => { this.isLoading.set(false); this.reportData.set(res.data); },
      error: (err: HttpErrorResponse) => { this.isLoading.set(false); this.reportData.set(null); this.errorMessage.set(err.error?.message || 'Unable to load report data.'); }
    });
  }

  protected onPage(e: PageEvent): void { this.page = e.pageIndex + 1; this.pageSize = e.pageSize; this.runReport(); }

  protected clearFilters(): void {
    this.fromDate = ''; this.toDate = ''; this.traderId = null; this.warehouseId = null; this.grainId = null;
    this.page = 1; this.runReport();
  }

  protected exportExcel(): void {
    this.reportService.exportExcel(this.selectedReportKey(), this.currentFilter()).subscribe({
      next: (blob) => this.triggerDownload(blob, `${this.selectedReportKey()}.xlsx`),
      error: (err: HttpErrorResponse) => this.errorMessage.set(err.error?.message || 'Excel export failed.')
    });
  }

  protected exportPdf(printMode: boolean): void {
    this.reportService.exportPdf(this.selectedReportKey(), this.currentFilter(), !printMode).subscribe({
      next: (blob) => {
        if (printMode) {
          const url = URL.createObjectURL(blob);
          const win = window.open(url, '_blank');
          if (!win) {
            this.errorMessage.set('Popup blocked. Please allow popups to print the report PDF.');
            URL.revokeObjectURL(url);
            return;
          }
          win.addEventListener('load', () => win.print());
          setTimeout(() => URL.revokeObjectURL(url), 60_000);
        } else {
          this.triggerDownload(blob, `${this.selectedReportKey()}.pdf`);
        }
      },
      error: (err: HttpErrorResponse) => this.errorMessage.set(err.error?.message || 'PDF export failed.')
    });
  }

  protected printCurrentPage(): void {
    window.print();
  }

  private currentFilter() {
    return {
      fromDate: this.fromDate || undefined,
      toDate: this.toDate || undefined,
      traderId: this.traderId,
      warehouseId: this.warehouseId,
      grainId: this.grainId,
      page: this.page,
      pageSize: this.pageSize
    };
  }

  private triggerDownload(blob: Blob, filename: string): void {
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = filename;
    a.click();
    URL.revokeObjectURL(url);
  }
}
