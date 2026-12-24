import { CommonModule, DatePipe, DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormArray, FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { InwardDto } from '../../core/models/inward.model';
import { LookupItem } from '../../core/models/master.model';
import { CreateLotAllocationItem, LotDto } from '../../core/models/quality-lot.model';
import { InwardService } from '../../core/services/inward.service';
import { MasterService } from '../../core/services/master.service';
import { QualityLotService } from '../../core/services/quality-lot.service';

@Component({
  selector: 'app-lots',
  standalone: true,
  imports: [
    CommonModule, DatePipe, DecimalPipe, FormsModule, ReactiveFormsModule,
    MatCardModule, MatTableModule, MatPaginatorModule, MatButtonModule, MatIconModule,
    MatFormFieldModule, MatInputModule, MatSelectModule, MatProgressBarModule
  ],
  templateUrl: './lots.component.html',
  styleUrls: ['../../shared/styles/_master-page.scss', './lots.component.scss']
})
export class LotsComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly qlService = inject(QualityLotService);
  private readonly inwardService = inject(InwardService);
  private readonly masterService = inject(MasterService);

  protected readonly displayedColumns = ['lotNo', 'traderGrain', 'location', 'quantities', 'grade', 'status', 'actions'];
  protected readonly items = signal<LotDto[]>([]);
  protected readonly readyInwards = signal<InwardDto[]>([]);
  protected readonly traders = signal<LookupItem[]>([]);
  protected readonly grains = signal<LookupItem[]>([]);
  protected readonly warehouses = signal<LookupItem[]>([]);
  protected readonly filterGodowns = signal<LookupItem[]>([]);
  protected readonly filterStacks = signal<LookupItem[]>([]);
  protected readonly allocGodowns = signal<LookupItem[]>([]);
  protected readonly allocStacksMap = signal<Record<number, LookupItem[]>>({});
  protected readonly totalCount = signal(0);
  protected readonly isLoading = signal(true);
  protected readonly isSaving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly successMessage = signal<string | null>(null);
  protected readonly panelMode = signal<'closed' | 'create' | 'allocate' | 'history'>('closed');
  protected readonly selectedLot = signal<LotDto | null>(null);
  protected readonly selectedInward = signal<InwardDto | null>(null);

  // All 8 Lot Register filters
  protected traderFilter: number | null = null;
  protected grainFilter: number | null = null;
  protected warehouseFilter: number | null = null;
  protected godownFilter: number | null = null;
  protected stackFilter: number | null = null;
  protected lotNoFilter = '';
  protected fromDateFilter = '';
  protected toDateFilter = '';
  protected statusFilter = '';
  protected page = 1;
  protected pageSize = 10;

  protected readonly createForm = this.fb.nonNullable.group({
    inwardId: [0, [Validators.required, Validators.min(1)]],
    cropYear: ['2026-27'],
    gradeCode: ['FAQ', [Validators.required]],
    bagType: ['JUTE_50KG', [Validators.required]],
    moisturePct: [11.5, [Validators.min(0), Validators.max(100)]],
    initialBags: [0, [Validators.required, Validators.min(0)]],
    initialWeight: [0, [Validators.required, Validators.min(0.001)]],
    monthlyStorageRate: [18, [Validators.min(0)]],
    declaredRatePerUnit: [0, [Validators.min(0)]],
    depositDate: [this.todayIso(), [Validators.required]]
  });

  protected readonly allocForm = this.fb.nonNullable.group({
    allocations: this.fb.array([])
  });

  protected get allocationsArray(): FormArray {
    return this.allocForm.controls.allocations as FormArray;
  }

  ngOnInit(): void {
    this.masterService.getLookup('traders').subscribe({ next: (r) => this.traders.set(r.data || []), error: () => undefined });
    this.masterService.getLookup('grains').subscribe({ next: (r) => this.grains.set(r.data || []), error: () => undefined });
    this.masterService.getLookup('warehouses').subscribe({ next: (r) => this.warehouses.set(r.data || []), error: () => undefined });
    this.refreshReadyInwards();
    this.loadLots();
  }

  protected onWarehouseFilterChange(): void {
    this.godownFilter = null;
    this.stackFilter = null;
    this.filterStacks.set([]);
    this.masterService.getLookup('godowns', this.warehouseFilter ? { warehouseId: this.warehouseFilter } : undefined)
      .subscribe({ next: (r) => this.filterGodowns.set(r.data || []), error: () => undefined });
    this.onSearch();
  }

  protected onGodownFilterChange(): void {
    this.stackFilter = null;
    this.masterService.getLookup('stacks', this.godownFilter ? { godownId: this.godownFilter } : undefined)
      .subscribe({ next: (r) => this.filterStacks.set(r.data || []), error: () => undefined });
    this.onSearch();
  }

  protected loadLots(): void {
    this.isLoading.set(true); this.errorMessage.set(null);
    this.qlService.getLots({
      traderId: this.traderFilter,
      grainId: this.grainFilter,
      warehouseId: this.warehouseFilter,
      godownId: this.godownFilter,
      stackId: this.stackFilter,
      lotNo: this.lotNoFilter,
      fromDate: this.fromDateFilter,
      toDate: this.toDateFilter,
      status: this.statusFilter,
      page: this.page,
      pageSize: this.pageSize
    }).subscribe({
      next: (res) => { this.isLoading.set(false); this.items.set(res.data?.items || []); this.totalCount.set(res.data?.totalCount || 0); },
      error: (err: HttpErrorResponse) => { this.isLoading.set(false); this.items.set([]); this.errorMessage.set(err.error?.message || 'Unable to load lot register.'); }
    });
  }

  protected onSearch(): void { this.page = 1; this.loadLots(); }
  protected onPage(e: PageEvent): void { this.page = e.pageIndex + 1; this.pageSize = e.pageSize; this.loadLots(); }

  protected clearFilters(): void {
    this.traderFilter = null; this.grainFilter = null; this.warehouseFilter = null;
    this.godownFilter = null; this.stackFilter = null; this.lotNoFilter = '';
    this.fromDateFilter = ''; this.toDateFilter = ''; this.statusFilter = '';
    this.filterGodowns.set([]); this.filterStacks.set([]);
    this.page = 1; this.loadLots();
  }

  protected openCreateLot(): void {
    this.clearAlerts();
    this.refreshReadyInwards();
    this.selectedInward.set(null);
    this.createForm.reset({
      inwardId: 0, cropYear: '2026-27', gradeCode: 'FAQ', bagType: 'JUTE_50KG',
      moisturePct: 11.5, initialBags: 0, initialWeight: 0, monthlyStorageRate: 18,
      declaredRatePerUnit: 0, depositDate: this.todayIso()
    });
    this.panelMode.set('create');
  }

  protected onInwardSelected(inwardId: number): void {
    const found = this.readyInwards().find((i) => i.inwardId === inwardId) ?? null;
    this.selectedInward.set(found);
    if (found) {
      this.createForm.patchValue({
        initialWeight: found.remainingWeightForLots,
        initialBags: Math.max(0, found.actualBags)
      });
    }
  }

  protected saveLot(): void {
    if (this.createForm.invalid || this.isSaving()) { this.createForm.markAllAsTouched(); return; }
    this.isSaving.set(true); this.clearAlerts();
    const raw = this.createForm.getRawValue();
    this.qlService.createLot({ ...raw, allocations: [] }).subscribe({
      next: (res) => {
        this.isSaving.set(false);
        this.panelMode.set('closed');
        this.successMessage.set(res.message || 'Lot created successfully.');
        this.refreshReadyInwards();
        this.loadLots();
      },
      error: (err: HttpErrorResponse) => { this.isSaving.set(false); this.errorMessage.set(err.error?.message || 'Unable to create lot.'); }
    });
  }

  protected openAllocate(lot: LotDto): void {
    this.clearAlerts();
    this.selectedLot.set(lot);
    this.allocationsArray.clear();
    this.allocStacksMap.set({});
    this.masterService.getLookup('godowns', { warehouseId: lot.warehouseId }).subscribe({
      next: (r) => this.allocGodowns.set(r.data || []),
      error: () => undefined
    });
    this.addAllocationRow();
    this.panelMode.set('allocate');
  }

  protected addAllocationRow(): void {
    const grp = this.fb.nonNullable.group({
      godownId: [0, [Validators.required, Validators.min(1)]],
      stackId: [0, [Validators.required, Validators.min(1)]],
      allocatedBags: [0, [Validators.required, Validators.min(0)]],
      allocatedWeight: [0, [Validators.required, Validators.min(0.001)]],
      allocationDate: [this.todayIso(), [Validators.required]]
    });
    this.allocationsArray.push(grp);
  }

  protected removeAllocationRow(idx: number): void {
    this.allocationsArray.removeAt(idx);
    // Re-index stack lookup map so remaining rows keep their own godown's stacks (M-15)
    const oldMap = this.allocStacksMap();
    const nextMap: Record<number, LookupItem[]> = {};
    Object.keys(oldMap).forEach((k) => {
      const i = Number(k);
      if (i < idx) nextMap[i] = oldMap[i];
      else if (i > idx) nextMap[i - 1] = oldMap[i];
    });
    this.allocStacksMap.set(nextMap);
  }

  protected onAllocGodownChange(rowIndex: number, godownId: number): void {
    this.allocationsArray.at(rowIndex).get('stackId')?.setValue(0);
    if (!godownId) return;
    this.masterService.getLookup('stacks', { godownId }).subscribe({
      next: (r) => {
        const current = { ...this.allocStacksMap() };
        current[rowIndex] = r.data || [];
        this.allocStacksMap.set(current);
      },
      error: () => undefined
    });
  }

  protected saveAllocations(): void {
    const lot = this.selectedLot();
    if (!lot || this.allocForm.invalid || this.allocationsArray.length === 0 || this.isSaving()) {
      this.allocForm.markAllAsTouched();
      return;
    }

    this.isSaving.set(true); this.clearAlerts();
    const allocations = this.allocationsArray.getRawValue() as CreateLotAllocationItem[];
    this.qlService.allocateLot(lot.lotId, allocations).subscribe({
      next: (res) => {
        this.isSaving.set(false);
        this.panelMode.set('closed');
        this.successMessage.set(res.message || 'Stock allocated successfully.');
        this.loadLots();
      },
      error: (err: HttpErrorResponse) => { this.isSaving.set(false); this.errorMessage.set(err.error?.message || 'Allocation failed.'); }
    });
  }

  protected openHistory(lot: LotDto): void {
    this.clearAlerts();
    this.qlService.getLotById(lot.lotId).subscribe({
      next: (res) => { this.selectedLot.set(res.data); this.panelMode.set('history'); },
      error: (err: HttpErrorResponse) => this.errorMessage.set(err.error?.message || 'Unable to load lot history.')
    });
  }

  private refreshReadyInwards(): void {
    this.inwardService.getReadyForLots().subscribe({ next: (r) => this.readyInwards.set(r.data || []), error: () => undefined });
  }

  private clearAlerts(): void { this.errorMessage.set(null); this.successMessage.set(null); }
  private todayIso(): string { return new Date().toISOString().slice(0, 10); }
}
