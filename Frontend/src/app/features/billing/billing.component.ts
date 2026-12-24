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
import {
  BillingRateConfigDto,
  ChargeCalculationPreview,
  PaymentDto,
  StorageChargeDto,
  TraderLedgerEntryDto,
  TraderOutstandingSummaryDto
} from '../../core/models/billing.model';
import { LookupItem } from '../../core/models/master.model';
import { LotDto } from '../../core/models/quality-lot.model';
import { AuthService } from '../../core/services/auth.service';
import { BillingService } from '../../core/services/billing.service';
import { MasterService } from '../../core/services/master.service';
import { QualityLotService } from '../../core/services/quality-lot.service';
import { ReasonDialogComponent } from '../../shared/components/reason-dialog/reason-dialog.component';

@Component({
  selector: 'app-billing',
  standalone: true,
  imports: [
    CommonModule, DatePipe, DecimalPipe, FormsModule, ReactiveFormsModule,
    MatCardModule, MatTableModule, MatPaginatorModule, MatButtonModule, MatIconModule,
    MatFormFieldModule, MatInputModule, MatSelectModule, MatCheckboxModule, MatProgressBarModule
  ],
  templateUrl: './billing.component.html',
  styleUrl: '../../shared/styles/_master-page.scss'
})
export class BillingComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly billingService = inject(BillingService);
  private readonly masterService = inject(MasterService);
  private readonly lotService = inject(QualityLotService);
  private readonly dialog = inject(MatDialog);
  protected readonly authService = inject(AuthService);

  protected readonly activeTab = signal<'charges' | 'payments' | 'ledger' | 'rates'>('charges');
  protected readonly rateConfigs = signal<BillingRateConfigDto[]>([]);
  protected readonly charges = signal<StorageChargeDto[]>([]);
  protected readonly payments = signal<PaymentDto[]>([]);
  protected readonly ledger = signal<TraderLedgerEntryDto[]>([]);
  protected readonly outstanding = signal<TraderOutstandingSummaryDto[]>([]);
  protected readonly traders = signal<LookupItem[]>([]);
  protected readonly warehouses = signal<LookupItem[]>([]);
  protected readonly lots = signal<LotDto[]>([]);
  protected readonly preview = signal<ChargeCalculationPreview | null>(null);
  protected readonly isLoading = signal(true);
  protected readonly isSaving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly successMessage = signal<string | null>(null);
  protected readonly showChargeForm = signal(false);
  protected readonly showPaymentForm = signal(false);
  protected readonly showRateForm = signal(false);

  protected chargeTotal = 0;
  protected paymentTotal = 0;
  protected ledgerTotal = 0;
  protected page = 1;
  protected traderFilter: number | null = null;

  protected readonly chargeColumns = ['chargeNo', 'traderLot', 'period', 'amount', 'balance', 'status', 'actions'];
  protected readonly paymentColumns = ['paymentNo', 'trader', 'mode', 'amount', 'status', 'actions'];
  protected readonly ledgerColumns = ['entryNo', 'date', 'trader', 'type', 'debit', 'credit', 'balance', 'narration'];
  protected readonly rateColumns = ['code', 'name', 'chargeType', 'method', 'rate', 'basis', 'status'];

  protected readonly chargeForm = this.fb.nonNullable.group({
    lotId: [0, [Validators.required, Validators.min(1)]],
    rateConfigId: [0, [Validators.required, Validators.min(1)]],
    billingFrom: [this.firstOfMonthIso(), Validators.required],
    billingTo: [this.todayIso(), Validators.required],
    discountAmount: [0, [Validators.min(0)]],
    remarks: ['']
  });

  protected readonly paymentForm = this.fb.nonNullable.group({
    paymentDate: [this.todayIso(), Validators.required],
    traderId: [0, [Validators.required, Validators.min(1)]],
    warehouseId: [0, [Validators.required, Validators.min(1)]],
    chargeId: [null as number | null],
    paymentType: ['RECEIPT', Validators.required],
    paymentMode: ['NEFT', Validators.required],
    referenceNo: [''],
    bankName: [''],
    paymentAmount: [0, [Validators.required, Validators.min(0.01)]],
    remarks: ['']
  });

  protected readonly rateForm = this.fb.nonNullable.group({
    configCode: ['', Validators.required],
    configName: ['', Validators.required],
    chargeType: ['STORAGE', Validators.required],
    rateMethod: ['MONTHLY_PER_QUINTAL', Validators.required],
    rateAmount: [0, [Validators.required, Validators.min(0)]],
    minBillDays: [1, [Validators.required, Validators.min(0)]],
    prorateDaily: [true],
    daysInMonthBasis: [30, [Validators.required, Validators.min(28), Validators.max(31)]],
    defaultCgstPct: [0, [Validators.min(0), Validators.max(100)]],
    defaultSgstPct: [0, [Validators.min(0), Validators.max(100)]],
    defaultIgstPct: [0, [Validators.min(0), Validators.max(100)]]
  });

  ngOnInit(): void {
    this.masterService.getLookup('traders').subscribe({ next: (r) => this.traders.set(r.data || []), error: () => undefined });
    this.masterService.getLookup('warehouses').subscribe({ next: (r) => this.warehouses.set(r.data || []), error: () => undefined });
    this.lotService.getLots({ page: 1, pageSize: 100 }).subscribe({ next: (r) => this.lots.set(r.data?.items || []), error: () => undefined });
    this.loadRates();
    this.loadCharges();
  }

  protected switchTab(tab: 'charges' | 'payments' | 'ledger' | 'rates'): void {
    this.activeTab.set(tab);
    this.page = 1;
    this.clearAlerts();
    if (tab === 'charges') this.loadCharges();
    else if (tab === 'payments') this.loadPayments();
    else if (tab === 'ledger') { this.loadOutstanding(); this.loadLedger(); }
    else this.loadRates();
  }

  protected loadRates(): void {
    this.billingService.getRateConfigs().subscribe({
      next: (res) => { this.rateConfigs.set(res.data || []); this.isLoading.set(false); },
      error: (err: HttpErrorResponse) => { this.isLoading.set(false); this.errorMessage.set(err.error?.message || 'Unable to load rate configs.'); }
    });
  }

  protected loadCharges(): void {
    this.isLoading.set(true);
    this.billingService.getCharges(this.traderFilter, undefined, this.page, 10).subscribe({
      next: (res) => { this.isLoading.set(false); this.charges.set(res.data?.items || []); this.chargeTotal = res.data?.totalCount || 0; },
      error: (err: HttpErrorResponse) => { this.isLoading.set(false); this.charges.set([]); this.errorMessage.set(err.error?.message || 'Unable to load charges.'); }
    });
  }

  protected loadPayments(): void {
    this.isLoading.set(true);
    this.billingService.getPayments(this.traderFilter, this.page, 10).subscribe({
      next: (res) => { this.isLoading.set(false); this.payments.set(res.data?.items || []); this.paymentTotal = res.data?.totalCount || 0; },
      error: (err: HttpErrorResponse) => { this.isLoading.set(false); this.payments.set([]); this.errorMessage.set(err.error?.message || 'Unable to load payments.'); }
    });
  }

  protected loadLedger(): void {
    this.isLoading.set(true);
    this.billingService.getTraderLedger(this.traderFilter, this.page, 15).subscribe({
      next: (res) => { this.isLoading.set(false); this.ledger.set(res.data?.items || []); this.ledgerTotal = res.data?.totalCount || 0; },
      error: (err: HttpErrorResponse) => { this.isLoading.set(false); this.ledger.set([]); this.errorMessage.set(err.error?.message || 'Unable to load trader ledger.'); }
    });
  }

  protected loadOutstanding(): void {
    this.billingService.getOutstandingSummary().subscribe({
      next: (res) => this.outstanding.set(res.data || []),
      error: () => undefined
    });
  }

  protected previewBill(): void {
    if (this.chargeForm.invalid) { this.chargeForm.markAllAsTouched(); return; }
    this.clearAlerts();
    this.billingService.previewCharge(this.chargeForm.getRawValue()).subscribe({
      next: (res) => this.preview.set(res.data),
      error: (err: HttpErrorResponse) => this.errorMessage.set(err.error?.message || 'Unable to preview calculation.')
    });
  }

  protected saveCharge(): void {
    if (this.chargeForm.invalid || this.isSaving()) { this.chargeForm.markAllAsTouched(); return; }
    this.isSaving.set(true); this.clearAlerts();
    this.billingService.createCharge(this.chargeForm.getRawValue()).subscribe({
      next: (res) => { this.isSaving.set(false); this.showChargeForm.set(false); this.preview.set(null); this.successMessage.set(res.message); this.loadCharges(); },
      error: (err: HttpErrorResponse) => { this.isSaving.set(false); this.errorMessage.set(err.error?.message || 'Failed to generate charge bill.'); }
    });
  }

  protected openPayForCharge(charge: StorageChargeDto): void {
    this.switchTab('payments');
    this.paymentForm.reset({
      paymentDate: this.todayIso(), traderId: charge.traderId, warehouseId: charge.warehouseId,
      chargeId: charge.chargeId, paymentType: 'RECEIPT', paymentMode: 'NEFT',
      referenceNo: '', bankName: '', paymentAmount: charge.balanceAmount,
      remarks: `Payment against ${charge.chargeNo}`
    });
    this.showPaymentForm.set(true);
  }

  protected savePayment(): void {
    if (this.paymentForm.invalid || this.isSaving()) { this.paymentForm.markAllAsTouched(); return; }
    this.isSaving.set(true); this.clearAlerts();
    this.billingService.recordPayment(this.paymentForm.getRawValue()).subscribe({
      next: (res) => { this.isSaving.set(false); this.showPaymentForm.set(false); this.successMessage.set(res.message); this.loadPayments(); },
      error: (err: HttpErrorResponse) => { this.isSaving.set(false); this.errorMessage.set(err.error?.message || 'Failed to record payment.'); }
    });
  }

  protected saveRateConfig(): void {
    if (this.rateForm.invalid || this.isSaving()) { this.rateForm.markAllAsTouched(); return; }
    this.isSaving.set(true); this.clearAlerts();
    this.billingService.createRateConfig({ ...this.rateForm.getRawValue(), isActive: true }).subscribe({
      next: (res) => { this.isSaving.set(false); this.showRateForm.set(false); this.successMessage.set(res.message); this.loadRates(); },
      error: (err: HttpErrorResponse) => { this.isSaving.set(false); this.errorMessage.set(err.error?.message || 'Failed to save rate config.'); }
    });
  }

  protected cancelCharge(charge: StorageChargeDto): void {
    this.dialog.open(ReasonDialogComponent, {
      data: {
        title: `Cancel Charge — ${charge.chargeNo}`,
        message: 'This will cancel the charge bill and post a REVERSAL credit to the trader ledger.',
        label: 'Cancellation Reason',
        confirmText: 'Cancel & Reverse',
        minLength: 5,
        required: true
      }
    }).afterClosed().subscribe((reason: string | null) => {
      if (!reason) return;
      this.billingService.cancelCharge(charge.chargeId, reason).subscribe({
        next: (res) => { this.successMessage.set(res.message); this.loadCharges(); },
        error: (err: HttpErrorResponse) => this.errorMessage.set(err.error?.message || 'Failed to cancel charge.')
      });
    });
  }

  protected downloadPaymentPdf(payment: PaymentDto): void {
    this.billingService.fetchPaymentPdf(payment.paymentId, true).subscribe({
      next: (blob) => {
        const url = URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url;
        a.download = `${payment.paymentNo}.pdf`;
        a.click();
        URL.revokeObjectURL(url);
      },
      error: (err: HttpErrorResponse) => this.errorMessage.set(err.error?.message || 'Unable to generate PDF.')
    });
  }

  protected onPage(e: PageEvent): void {
    this.page = e.pageIndex + 1;
    if (this.activeTab() === 'charges') this.loadCharges();
    else if (this.activeTab() === 'payments') this.loadPayments();
    else if (this.activeTab() === 'ledger') this.loadLedger();
  }

  private clearAlerts(): void { this.errorMessage.set(null); this.successMessage.set(null); }
  private todayIso(): string { return new Date().toISOString().slice(0, 10); }
  private firstOfMonthIso(): string { const d = new Date(); return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-01`; }
}
