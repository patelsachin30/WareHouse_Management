import { CommonModule, DatePipe, DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { LookupItem } from '../../core/models/master.model';
import { EligibleLotForReceipt, WarehouseReceiptDto } from '../../core/models/receipt.model';
import { AuthService } from '../../core/services/auth.service';
import { MasterService } from '../../core/services/master.service';
import { ReceiptService } from '../../core/services/receipt.service';
import { ReasonDialogComponent } from '../../shared/components/reason-dialog/reason-dialog.component';

@Component({
  selector: 'app-receipts',
  standalone: true,
  imports: [
    CommonModule, DatePipe, DecimalPipe, FormsModule, ReactiveFormsModule,
    MatCardModule, MatTableModule, MatPaginatorModule, MatButtonModule, MatIconModule,
    MatFormFieldModule, MatInputModule, MatSelectModule, MatCheckboxModule, MatProgressBarModule
  ],
  templateUrl: './receipts.component.html',
  styleUrls: ['../../shared/styles/_master-page.scss', './receipts.component.scss']
})
export class ReceiptsComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly receiptService = inject(ReceiptService);
  private readonly dialog = inject(MatDialog);
  private readonly masterService = inject(MasterService);
  protected readonly authService = inject(AuthService);

  protected readonly displayedColumns = ['receiptNo', 'trader', 'lots', 'qty', 'status', 'actions'];
  protected readonly items = signal<WarehouseReceiptDto[]>([]);
  protected readonly traders = signal<LookupItem[]>([]);
  protected readonly warehouses = signal<LookupItem[]>([]);
  protected readonly eligibleLots = signal<EligibleLotForReceipt[]>([]);
  protected readonly selectedLotIds = signal<Set<number>>(new Set());
  protected readonly totalCount = signal(0);
  protected readonly isLoading = signal(true);
  protected readonly isSaving = signal(false);
  protected readonly panelMode = signal<'closed' | 'create' | 'view'>('closed');
  protected readonly selectedReceipt = signal<WarehouseReceiptDto | null>(null);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly successMessage = signal<string | null>(null);

  protected search = '';
  protected traderFilter: number | null = null;
  protected warehouseFilter: number | null = null;
  protected statusFilter = '';
  protected fromDateFilter = '';
  protected toDateFilter = '';
  protected page = 1;
  protected pageSize = 10;

  protected readonly createForm = this.fb.nonNullable.group({
    traderId: [0, [Validators.required, Validators.min(1)]],
    warehouseId: [0, [Validators.required, Validators.min(1)]],
    receiptDate: [this.todayIso(), [Validators.required]],
    receiptType: ['NON_NEGOTIABLE', [Validators.required]],
    validUntil: [''],
    insuredValue: [0, [Validators.min(0)]],
    insurancePolicyNo: [''],
    remarks: ['']
  });

  ngOnInit(): void {
    this.masterService.getLookup('traders').subscribe({ next: (r) => this.traders.set(r.data || []), error: () => undefined });
    this.masterService.getLookup('warehouses').subscribe({ next: (r) => this.warehouses.set(r.data || []), error: () => undefined });
    this.loadReceipts();
  }

  protected loadReceipts(): void {
    this.isLoading.set(true); this.errorMessage.set(null);
    this.receiptService.getPaged({
      search: this.search, traderId: this.traderFilter, warehouseId: this.warehouseFilter,
      status: this.statusFilter, fromDate: this.fromDateFilter, toDate: this.toDateFilter,
      page: this.page, pageSize: this.pageSize
    }).subscribe({
      next: (res) => { this.isLoading.set(false); this.items.set(res.data?.items || []); this.totalCount.set(res.data?.totalCount || 0); },
      error: (err: HttpErrorResponse) => { this.isLoading.set(false); this.items.set([]); this.errorMessage.set(err.error?.message || 'Unable to load receipts.'); }
    });
  }

  protected onSearch(): void { this.page = 1; this.loadReceipts(); }
  protected onPage(e: PageEvent): void { this.page = e.pageIndex + 1; this.pageSize = e.pageSize; this.loadReceipts(); }
  protected clearFilters(): void {
    this.search = ''; this.traderFilter = null; this.warehouseFilter = null;
    this.statusFilter = ''; this.fromDateFilter = ''; this.toDateFilter = '';
    this.page = 1; this.loadReceipts();
  }

  protected openCreate(): void {
    this.clearAlerts();
    this.eligibleLots.set([]);
    this.selectedLotIds.set(new Set());
    this.createForm.reset({
      traderId: 0, warehouseId: 0, receiptDate: this.todayIso(),
      receiptType: 'NON_NEGOTIABLE', validUntil: '', insuredValue: 0,
      insurancePolicyNo: '', remarks: ''
    });
    this.panelMode.set('create');
  }

  protected loadEligibleLots(): void {
    const { traderId, warehouseId } = this.createForm.getRawValue();
    this.selectedLotIds.set(new Set());
    if (!traderId || !warehouseId) { this.eligibleLots.set([]); return; }
    this.receiptService.getEligibleLots(traderId, warehouseId).subscribe({
      next: (res) => this.eligibleLots.set(res.data || []),
      error: (err: HttpErrorResponse) => this.errorMessage.set(err.error?.message || 'Unable to load eligible lots.')
    });
  }

  protected toggleLot(lotId: number): void {
    const next = new Set(this.selectedLotIds());
    if (next.has(lotId)) next.delete(lotId); else next.add(lotId);
    this.selectedLotIds.set(next);
  }

  protected selectedTotals(): { count: number; bags: number; qtl: number } {
    const ids = this.selectedLotIds();
    const chosen = this.eligibleLots().filter((l) => ids.has(l.lotId));
    return {
      count: chosen.length,
      bags: chosen.reduce((a, b) => a + b.availableBags, 0),
      qtl: Number(chosen.reduce((a, b) => a + b.quantityQuintals, 0).toFixed(3))
    };
  }

  protected issueReceipt(): void {
    const ids = this.selectedLotIds();
    if (this.createForm.invalid || ids.size === 0 || this.isSaving()) {
      this.createForm.markAllAsTouched();
      if (ids.size === 0) this.errorMessage.set('Select at least one eligible lot to generate a receipt.');
      return;
    }

    const raw = this.createForm.getRawValue();
    const chosen = this.eligibleLots().filter((l) => ids.has(l.lotId));
    this.isSaving.set(true); this.clearAlerts();

    this.receiptService.create({
      receiptDate: raw.receiptDate,
      receiptType: raw.receiptType,
      validUntil: raw.validUntil || null,
      insuredValue: Number(raw.insuredValue) || 0,
      insurancePolicyNo: raw.insurancePolicyNo || null,
      remarks: raw.remarks || null,
      lots: chosen.map((l) => ({ lotId: l.lotId, expectedBags: l.availableBags, expectedWeight: l.availableWeight }))
    }).subscribe({
      next: (res) => {
        this.isSaving.set(false);
        this.panelMode.set('closed');
        this.successMessage.set(res.message || 'Warehouse Receipt issued.');
        this.loadReceipts();
      },
      error: (err: HttpErrorResponse) => {
        this.isSaving.set(false);
        this.errorMessage.set(err.error?.message || 'Unable to issue receipt.');
      }
    });
  }

  protected openView(row: WarehouseReceiptDto): void {
    this.clearAlerts();
    this.receiptService.getById(row.receiptId).subscribe({
      next: (res) => { this.selectedReceipt.set(res.data); this.panelMode.set('view'); },
      error: (err: HttpErrorResponse) => this.errorMessage.set(err.error?.message || 'Unable to load receipt details.')
    });
  }

  protected handlePdf(row: WarehouseReceiptDto, mode: 'print' | 'download' | 'reprint'): void {
    const isDownload = mode === 'download' || mode === 'reprint';
    const isReprint = mode === 'reprint';
    this.receiptService.fetchPdf(row.receiptId, isDownload, isReprint).subscribe({
      next: (blob) => {
        const url = URL.createObjectURL(blob);
        if (mode === 'print') {
          const win = window.open(url, '_blank');
          if (!win) {
            this.errorMessage.set('Popup blocked. Please allow popups to print the receipt PDF.');
            URL.revokeObjectURL(url);
            return;
          }
          win.addEventListener('load', () => win.print());
          setTimeout(() => URL.revokeObjectURL(url), 60_000);
        } else {
          const a = document.createElement('a');
          a.href = url;
          a.download = `${row.receiptNo}${isReprint ? '_REPRINT' : ''}.pdf`;
          a.click();
          URL.revokeObjectURL(url);
        }
        this.successMessage.set(`${row.receiptNo} PDF ${mode === 'print' ? 'opened for printing' : 'downloaded'}.`);
      },
      error: (err: HttpErrorResponse) => this.extractBlobError(err, 'Unable to generate PDF.')
    });
  }

  protected requestCancel(row: WarehouseReceiptDto): void {
    this.dialog.open(ReasonDialogComponent, {
      data: {
        title: `Request Cancellation — ${row.receiptNo}`,
        label: 'Cancellation Reason',
        placeholder: 'Explain why this receipt should be cancelled...',
        confirmText: 'Submit Request',
        minLength: 5,
        required: true
      }
    }).afterClosed().subscribe((reason: string | null) => {
      if (!reason) return;
      this.receiptService.requestCancellation(row.receiptId, reason).subscribe({
        next: (res) => { this.successMessage.set(res.message); this.loadReceipts(); },
        error: (err: HttpErrorResponse) => this.errorMessage.set(err.error?.message || 'Failed to request cancellation.')
      });
    });
  }

  protected approveCancel(row: WarehouseReceiptDto): void {
    this.dialog.open(ReasonDialogComponent, {
      data: {
        title: `Approve Cancellation — ${row.receiptNo}`,
        message: 'This will permanently cancel the warehouse receipt.',
        label: 'Approval Remarks',
        defaultValue: 'Approved',
        confirmText: 'Approve Cancellation',
        required: false
      }
    }).afterClosed().subscribe((remarks: string | null) => {
      if (remarks === null || remarks === undefined) return;
      this.receiptService.approveCancellation(row.receiptId, remarks || 'Approved').subscribe({
        next: (res) => { this.successMessage.set(res.message); this.loadReceipts(); this.panelMode.set('closed'); },
        error: (err: HttpErrorResponse) => this.errorMessage.set(err.error?.message || 'Failed to approve cancellation.')
      });
    });
  }

  protected rejectCancel(row: WarehouseReceiptDto): void {
    this.dialog.open(ReasonDialogComponent, {
      data: {
        title: `Reject Cancellation — ${row.receiptNo}`,
        label: 'Rejection Remarks',
        defaultValue: 'Rejected',
        confirmText: 'Reject Request',
        required: false
      }
    }).afterClosed().subscribe((remarks: string | null) => {
      if (remarks === null || remarks === undefined) return;
      this.receiptService.rejectCancellation(row.receiptId, remarks || 'Rejected').subscribe({
        next: (res) => { this.successMessage.set(res.message); this.loadReceipts(); },
        error: (err: HttpErrorResponse) => this.errorMessage.set(err.error?.message || 'Failed to reject cancellation.')
      });
    });
  }

  private extractBlobError(err: HttpErrorResponse, fallback: string): void {
    if (err.error instanceof Blob) {
      err.error.text().then((txt) => {
        try { this.errorMessage.set((JSON.parse(txt) as { message?: string }).message || fallback); }
        catch { this.errorMessage.set(fallback); }
      }).catch(() => this.errorMessage.set(fallback));
      return;
    }
    this.errorMessage.set(err.error?.message || fallback);
  }

  private clearAlerts(): void { this.errorMessage.set(null); this.successMessage.set(null); }
  private todayIso(): string { return new Date().toISOString().slice(0, 10); }
}
