import { CommonModule, DatePipe, DecimalPipe } from '@angular/common';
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
import { MatTableModule } from '@angular/material/table';
import { LookupItem } from '../../core/models/master.model';
import { StockLedgerEntry, StockSummaryItem } from '../../core/models/outward-stock.model';
import { MasterService } from '../../core/services/master.service';
import { OutwardStockService } from '../../core/services/outward-stock.service';

@Component({
  selector: 'app-stock-ledger',
  standalone: true,
  imports: [
    CommonModule, DatePipe, DecimalPipe, FormsModule,
    MatCardModule, MatTableModule, MatPaginatorModule, MatButtonModule, MatIconModule,
    MatFormFieldModule, MatInputModule, MatSelectModule, MatProgressBarModule
  ],
  templateUrl: './stock-ledger.component.html',
  styleUrl: '../../shared/styles/_master-page.scss'
})
export class StockLedgerComponent implements OnInit {
  private readonly service = inject(OutwardStockService);
  private readonly masterService = inject(MasterService);

  protected readonly summaryColumns = ['key', 'name', 'location', 'bags', 'qtl', 'utilization', 'status'];
  protected readonly ledgerColumns = ['entryNo', 'date', 'lot', 'location', 'movement', 'inOut', 'balance', 'remarks'];

  protected readonly activeTab = signal<'summary' | 'ledger'>('summary');
  protected readonly groupBy = signal<'trader' | 'lot' | 'warehouse' | 'godown' | 'stack'>('lot');
  protected readonly summaryItems = signal<StockSummaryItem[]>([]);
  protected readonly ledgerItems = signal<StockLedgerEntry[]>([]);
  protected readonly ledgerTotal = signal(0);
  protected readonly traders = signal<LookupItem[]>([]);
  protected readonly warehouses = signal<LookupItem[]>([]);
  protected readonly isLoading = signal(true);
  protected readonly errorMessage = signal<string | null>(null);

  protected traderFilter: number | null = null;
  protected warehouseFilter: number | null = null;
  protected movementFilter = '';
  protected sourceFilter = '';
  protected fromDateFilter = '';
  protected toDateFilter = '';
  protected page = 1;
  protected pageSize = 15;

  ngOnInit(): void {
    this.masterService.getLookup('traders').subscribe({ next: (r) => this.traders.set(r.data || []), error: () => undefined });
    this.masterService.getLookup('warehouses').subscribe({ next: (r) => this.warehouses.set(r.data || []), error: () => undefined });
    this.loadSummary();
  }

  protected switchTab(tab: 'summary' | 'ledger'): void {
    this.activeTab.set(tab);
    if (tab === 'summary') this.loadSummary(); else this.loadLedger();
  }

  protected setGroupBy(g: 'trader' | 'lot' | 'warehouse' | 'godown' | 'stack'): void {
    this.groupBy.set(g);
    this.loadSummary();
  }

  protected loadSummary(): void {
    this.isLoading.set(true); this.errorMessage.set(null);
    this.service.getStockSummary({
      groupBy: this.groupBy(),
      traderId: this.traderFilter,
      warehouseId: this.warehouseFilter
    }).subscribe({
      next: (res) => { this.isLoading.set(false); this.summaryItems.set(res.data || []); },
      error: (err: HttpErrorResponse) => { this.isLoading.set(false); this.summaryItems.set([]); this.errorMessage.set(err.error?.message || 'Unable to load stock summary.'); }
    });
  }

  protected loadLedger(): void {
    this.isLoading.set(true); this.errorMessage.set(null);
    this.service.getLedger({
      traderId: this.traderFilter,
      warehouseId: this.warehouseFilter,
      movementType: this.movementFilter,
      sourceType: this.sourceFilter,
      fromDate: this.fromDateFilter,
      toDate: this.toDateFilter,
      page: this.page,
      pageSize: this.pageSize
    }).subscribe({
      next: (res) => { this.isLoading.set(false); this.ledgerItems.set(res.data?.items || []); this.ledgerTotal.set(res.data?.totalCount || 0); },
      error: (err: HttpErrorResponse) => { this.isLoading.set(false); this.ledgerItems.set([]); this.errorMessage.set(err.error?.message || 'Unable to load stock ledger.'); }
    });
  }

  protected onPage(e: PageEvent): void { this.page = e.pageIndex + 1; this.pageSize = e.pageSize; this.loadLedger(); }
}
