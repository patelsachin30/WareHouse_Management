import { CommonModule, DatePipe, DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormArray, FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { LookupItem } from '../../core/models/master.model';
import { AvailableLotAllocation, OutwardDto } from '../../core/models/outward-stock.model';
import { AuthService } from '../../core/services/auth.service';
import { MasterService } from '../../core/services/master.service';
import { OutwardStockService } from '../../core/services/outward-stock.service';
import { ConfirmDialogComponent } from '../../shared/components/confirm-dialog/confirm-dialog.component';
import { ReasonDialogComponent } from '../../shared/components/reason-dialog/reason-dialog.component';

@Component({
  selector: 'app-outward',
  standalone: true,
  imports: [
    CommonModule, DatePipe, DecimalPipe, FormsModule, ReactiveFormsModule,
    MatCardModule, MatTableModule, MatPaginatorModule, MatButtonModule, MatIconModule,
    MatFormFieldModule, MatInputModule, MatSelectModule, MatProgressBarModule
  ],
  templateUrl: './outward.component.html',
  styleUrl: '../../shared/styles/_master-page.scss'
})
export class OutwardComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly service = inject(OutwardStockService);
  private readonly masterService = inject(MasterService);
  private readonly dialog = inject(MatDialog);
  protected readonly authService = inject(AuthService);

  protected readonly displayedColumns = ['outwardNo', 'trader', 'vehicle', 'qty', 'gatePass', 'status', 'actions'];
  protected readonly items = signal<OutwardDto[]>([]);
  protected readonly traders = signal<LookupItem[]>([]);
  protected readonly warehouses = signal<LookupItem[]>([]);
  protected readonly availableAllocations = signal<AvailableLotAllocation[]>([]);
  protected readonly totalCount = signal(0);
  protected readonly isLoading = signal(true);
  protected readonly isSaving = signal(false);
  protected readonly showForm = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly successMessage = signal<string | null>(null);

  protected search = '';
  protected traderFilter: number | null = null;
  protected statusFilter = '';
  protected page = 1;
  protected pageSize = 10;

  protected readonly form = this.fb.nonNullable.group({
    outwardDate: [this.todayIso(), [Validators.required]],
    traderId: [0, [Validators.required, Validators.min(1)]],
    warehouseId: [0, [Validators.required, Validators.min(1)]],
    vehicleNo: ['', [Validators.required, Validators.maxLength(30)]],
    driverName: [''],
    driverMobile: [''],
    deliveryOrderNo: [''],
    remarks: [''],
    lines: this.fb.array([])
  });

  protected get linesArray(): FormArray {
    return this.form.controls.lines as FormArray;
  }

  ngOnInit(): void {
    this.masterService.getLookup('traders').subscribe({ next: (r) => this.traders.set(r.data || []), error: () => undefined });
    this.masterService.getLookup('warehouses').subscribe({ next: (r) => this.warehouses.set(r.data || []), error: () => undefined });
    this.loadOutwards();
  }

  protected loadOutwards(): void {
    this.isLoading.set(true); this.errorMessage.set(null);
    this.service.getOutwards({
      search: this.search, traderId: this.traderFilter, status: this.statusFilter,
      page: this.page, pageSize: this.pageSize
    }).subscribe({
      next: (res) => { this.isLoading.set(false); this.items.set(res.data?.items || []); this.totalCount.set(res.data?.totalCount || 0); },
      error: (err: HttpErrorResponse) => { this.isLoading.set(false); this.items.set([]); this.errorMessage.set(err.error?.message || 'Unable to load outward register.'); }
    });
  }

  protected openCreate(): void {
    this.errorMessage.set(null); this.successMessage.set(null);
    this.availableAllocations.set([]);
    this.linesArray.clear();
    this.form.reset({
      outwardDate: this.todayIso(), traderId: 0, warehouseId: 0,
      vehicleNo: '', driverName: '', driverMobile: '', deliveryOrderNo: '', remarks: ''
    });
    this.addLine();
    this.showForm.set(true);
  }

  protected loadAvailableAllocations(): void {
    // Clear stale selections when trader or warehouse changes so mismatched lots cannot be submitted (M-15)
    this.linesArray.controls.forEach((c) => c.get('allocationKey')?.setValue(''));
    const { traderId, warehouseId } = this.form.getRawValue();
    if (!traderId) { this.availableAllocations.set([]); return; }
    this.service.getAvailableAllocations(traderId, warehouseId || null).subscribe({
      next: (res) => this.availableAllocations.set(res.data || []),
      error: () => this.availableAllocations.set([])
    });
  }

  protected addLine(): void {
    this.linesArray.push(this.fb.nonNullable.group({
      allocationKey: ['', Validators.required],
      requestedBags: [0, [Validators.required, Validators.min(0)]],
      requestedWeight: [0, [Validators.required, Validators.min(0.001)]]
    }));
  }

  protected removeLine(idx: number): void { this.linesArray.removeAt(idx); }

  protected selectedAllocation(idx: number): AvailableLotAllocation | undefined {
    const key = String(this.linesArray.at(idx).get('allocationKey')?.value || '');
    return this.availableAllocations().find((a) => `${a.lotId}:${a.allocationId}` === key);
  }

  protected saveOutward(): void {
    if (this.form.invalid || this.linesArray.length === 0 || this.isSaving()) {
      this.form.markAllAsTouched();
      return;
    }

    const lines = this.linesArray.controls.map((c) => {
      const [lotId, allocationId] = String(c.get('allocationKey')?.value).split(':').map(Number);
      return {
        lotId,
        allocationId,
        requestedBags: Number(c.get('requestedBags')?.value) || 0,
        requestedWeight: Number(c.get('requestedWeight')?.value) || 0
      };
    });

    const val = this.form.getRawValue();
    this.isSaving.set(true); this.errorMessage.set(null); this.successMessage.set(null);
    this.service.createOutward({
      outwardDate: val.outwardDate,
      traderId: val.traderId,
      warehouseId: val.warehouseId,
      vehicleNo: val.vehicleNo,
      driverName: val.driverName || null,
      driverMobile: val.driverMobile || null,
      deliveryOrderNo: val.deliveryOrderNo || null,
      remarks: val.remarks || null,
      lines
    }).subscribe({
      next: (res) => { this.isSaving.set(false); this.showForm.set(false); this.successMessage.set(res.message); this.loadOutwards(); },
      error: (err: HttpErrorResponse) => { this.isSaving.set(false); this.errorMessage.set(err.error?.message || 'Unable to save outward request.'); }
    });
  }

  protected approve(row: OutwardDto): void {
    this.dialog.open(ConfirmDialogComponent, {
      data: {
        title: `Approve Outward — ${row.outwardNo}`,
        message: `Approve releasing ${row.totalNetWeight} ${row.unitCode} (${row.totalBags} bags)? Stock will be deducted atomically.`,
        confirmText: 'Approve & Deduct Stock',
        confirmColor: 'primary'
      }
    }).afterClosed().subscribe((confirmed: boolean) => {
      if (!confirmed) return;
      this.service.approveOutward(row.outwardId).subscribe({
        next: (res) => { this.successMessage.set(res.message); this.loadOutwards(); },
        error: (err: HttpErrorResponse) => this.errorMessage.set(err.error?.message || 'Approval failed.')
      });
    });
  }

  protected createGatePass(row: OutwardDto): void {
    this.dialog.open(ReasonDialogComponent, {
      data: {
        title: `Generate Gate Pass — ${row.outwardNo}`,
        label: 'Security Guard Name (optional)',
        placeholder: 'Guard name on duty',
        confirmText: 'Generate Gate Pass',
        required: false
      }
    }).afterClosed().subscribe((guard: string | null) => {
      if (guard === null || guard === undefined) return;
      this.service.generateGatePass(row.outwardId, guard || undefined).subscribe({
        next: (res) => { this.successMessage.set(res.message); this.loadOutwards(); },
        error: (err: HttpErrorResponse) => this.errorMessage.set(err.error?.message || 'Failed to generate gate pass.')
      });
    });
  }

  protected cancel(row: OutwardDto): void {
    this.dialog.open(ReasonDialogComponent, {
      data: {
        title: `Cancel Outward — ${row.outwardNo}`,
        message: 'If approved, stock will be restored atomically via immutable REVERSAL entries.',
        label: 'Cancellation Reason',
        confirmText: 'Cancel & Reverse Stock',
        minLength: 5,
        required: true
      }
    }).afterClosed().subscribe((reason: string | null) => {
      if (!reason) return;
      this.service.cancelOutward(row.outwardId, reason).subscribe({
        next: (res) => { this.successMessage.set(res.message); this.loadOutwards(); },
        error: (err: HttpErrorResponse) => this.errorMessage.set(err.error?.message || 'Cancellation failed.')
      });
    });
  }

  protected downloadPdf(row: OutwardDto, type: 'outward' | 'gatepass'): void {
    const obs = type === 'outward'
      ? this.service.fetchOutwardPdf(row.outwardId, true)
      : this.service.fetchGatePassPdf(row.outwardId, true);
    obs.subscribe({
      next: (blob) => {
        const url = URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url;
        a.download = type === 'outward' ? `${row.outwardNo}.pdf` : `${row.gatePassNo || 'GATE_PASS'}.pdf`;
        a.click();
        URL.revokeObjectURL(url);
      },
      error: (err: HttpErrorResponse) => this.errorMessage.set(err.error?.message || 'Unable to generate PDF.')
    });
  }

  protected onSearch(): void { this.page = 1; this.loadOutwards(); }
  protected onPage(e: PageEvent): void { this.page = e.pageIndex + 1; this.pageSize = e.pageSize; this.loadOutwards(); }
  private todayIso(): string { return new Date().toISOString().slice(0, 10); }
}
