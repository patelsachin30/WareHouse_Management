import { CommonModule, DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDialog, MatDialogModule } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { TraderDto } from '../../../core/models/master.model';
import { MasterService } from '../../../core/services/master.service';
import { ConfirmDialogComponent } from '../../../shared/components/confirm-dialog/confirm-dialog.component';

@Component({
  selector: 'app-traders',
  standalone: true,
  imports: [
    CommonModule, DecimalPipe, FormsModule, ReactiveFormsModule,
    MatCardModule, MatTableModule, MatPaginatorModule, MatButtonModule, MatIconModule,
    MatFormFieldModule, MatInputModule, MatSelectModule, MatProgressBarModule, MatDialogModule
  ],
  templateUrl: './traders.component.html',
  styleUrl: '../../../shared/styles/_master-page.scss'
})
export class TradersComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly masterService = inject(MasterService);
  private readonly dialog = inject(MatDialog);

  protected readonly displayedColumns = ['traderCode', 'businessName', 'contact', 'gstin', 'balance', 'kycStatus', 'status', 'actions'];
  protected readonly items = signal<TraderDto[]>([]);
  protected readonly totalCount = signal(0);
  protected readonly isLoading = signal(true);
  protected readonly isSaving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly successMessage = signal<string | null>(null);
  protected readonly formMode = signal<'closed' | 'create' | 'edit' | 'view'>('closed');
  protected readonly selectedId = signal<number | null>(null);

  protected search = '';
  protected traderTypeFilter = '';
  protected statusFilter: '' | 'true' | 'false' = '';
  protected page = 1;
  protected pageSize = 10;

  protected readonly form = this.fb.nonNullable.group({
    traderCode: ['', [Validators.maxLength(30)]],
    traderType: ['TRADER' as 'TRADER' | 'FARMER' | 'FPO' | 'MILLER' | 'CORPORATE', [Validators.required]],
    businessName: ['', [Validators.required, Validators.maxLength(200)]],
    contactPerson: ['', [Validators.required, Validators.maxLength(150)]],
    mobileNo: ['', [Validators.required, Validators.maxLength(20)]],
    alternateMobile: [''],
    email: ['', [Validators.email]],
    gstin: ['', [Validators.maxLength(15)]],
    pan: ['', [Validators.maxLength(10)]],
    mandiLicenseNo: [''],
    aadhaarLast4: ['', [Validators.pattern(/^\d{4}$/)]],
    addressLine1: ['', [Validators.required, Validators.maxLength(250)]],
    city: ['', [Validators.required, Validators.maxLength(100)]],
    district: [''],
    state: ['', [Validators.required, Validators.maxLength(100)]],
    pincode: ['', [Validators.required, Validators.maxLength(10)]],
    bankName: [''],
    bankAccountNo: [''],
    bankIfsc: [''],
    creditLimit: [0, [Validators.required, Validators.min(0)]],
    openingBalance: [0, [Validators.required]],
    kycStatus: ['PENDING' as 'PENDING' | 'VERIFIED' | 'REJECTED', [Validators.required]]
  });

  private codeRequestSeq = 0;

  ngOnInit(): void { this.load(); }

  protected load(): void {
    this.isLoading.set(true); this.errorMessage.set(null);
    this.masterService.getPaged<TraderDto>('traders', {
      search: this.search,
      traderType: this.traderTypeFilter,
      isActive: this.statusFilter === '' ? null : this.statusFilter === 'true',
      page: this.page, pageSize: this.pageSize
    }).subscribe({
      next: (res) => { this.isLoading.set(false); this.items.set(res.data?.items || []); this.totalCount.set(res.data?.totalCount || 0); },
      error: (err: HttpErrorResponse) => { this.isLoading.set(false); this.items.set([]); this.errorMessage.set(err.error?.message || 'Unable to load traders.'); }
    });
  }

  protected onSearch(): void { this.page = 1; this.load(); }
  protected onPage(e: PageEvent): void { this.page = e.pageIndex + 1; this.pageSize = e.pageSize; this.load(); }

  protected openCreate(): void {
    this.selectedId.set(null); this.formMode.set('create'); this.form.enable();
    this.form.reset({
      traderCode: '', traderType: 'TRADER', businessName: '', contactPerson: '', mobileNo: '',
      alternateMobile: '', email: '', gstin: '', pan: '', mandiLicenseNo: '', aadhaarLast4: '',
      addressLine1: '', city: '', district: '', state: '', pincode: '',
      bankName: '', bankAccountNo: '', bankIfsc: '', creditLimit: 0, openingBalance: 0, kycStatus: 'PENDING'
    });
    this.errorMessage.set(null); this.successMessage.set(null);
    this.fetchNextCode('TRADER');
  }

  protected onTraderTypeChange(traderType: string): void {
    if (this.formMode() === 'create') {
      this.fetchNextCode(traderType);
    }
  }

  private fetchNextCode(traderType: string): void {
    const seq = ++this.codeRequestSeq;
    this.masterService.getNextCode('traders', { traderType }).subscribe({
      next: (res) => {
        if (seq === this.codeRequestSeq && this.formMode() === 'create') {
          this.form.controls.traderCode.setValue(res.data || '');
        }
      },
      error: () => undefined
    });
  }

  protected openRecord(row: TraderDto, mode: 'edit' | 'view'): void {
    this.selectedId.set(row.traderId); this.formMode.set(mode);
    this.form.reset({
      traderCode: row.traderCode, traderType: row.traderType, businessName: row.businessName,
      contactPerson: row.contactPerson, mobileNo: row.mobileNo, alternateMobile: row.alternateMobile || '',
      email: row.email || '', gstin: row.gstin || '', pan: row.pan || '', mandiLicenseNo: row.mandiLicenseNo || '',
      aadhaarLast4: row.aadhaarLast4 || '', addressLine1: row.addressLine1, city: row.city,
      district: row.district || '', state: row.state, pincode: row.pincode, bankName: row.bankName || '',
      bankAccountNo: row.bankAccountNo || '', bankIfsc: row.bankIfsc || '', creditLimit: row.creditLimit,
      openingBalance: row.openingBalance, kycStatus: row.kycStatus
    });
    if (mode === 'view') this.form.disable(); else { this.form.enable(); this.form.controls.openingBalance.disable(); }
    this.errorMessage.set(null); this.successMessage.set(null);
  }

  protected save(): void {
    if (this.form.invalid || this.isSaving()) { this.form.markAllAsTouched(); return; }
    this.isSaving.set(true); this.errorMessage.set(null); this.successMessage.set(null);
    const raw = this.form.getRawValue();
    const payload = {
      ...raw,
      email: raw.email || null,
      gstin: raw.gstin || null,
      pan: raw.pan || null,
      aadhaarLast4: raw.aadhaarLast4 || null
    };
    const id = this.selectedId();
    const obs = id
      ? this.masterService.update<TraderDto>('traders', id, payload)
      : this.masterService.create<TraderDto>('traders', payload);
    obs.subscribe({
      next: (res) => { this.isSaving.set(false); this.formMode.set('closed'); this.successMessage.set(res.message || 'Trader saved.'); this.load(); },
      error: (err: HttpErrorResponse) => { this.isSaving.set(false); this.errorMessage.set(err.error?.message || 'Unable to save trader.'); }
    });
  }

  protected toggleStatus(row: TraderDto): void {
    const nextState = !row.isActive;
    const execute = () => this.masterService.updateStatus<TraderDto>('traders', row.traderId, nextState).subscribe({
      next: () => { this.successMessage.set(`${row.businessName} ${nextState ? 'activated' : 'deactivated'}.`); this.load(); },
      error: (err: HttpErrorResponse) => this.errorMessage.set(err.error?.message || 'Failed to update status.')
    });
    if (!nextState) {
      this.dialog.open(ConfirmDialogComponent, {
        data: { title: 'Deactivate Trader', message: `Are you sure you want to deactivate "${row.businessName} (${row.traderCode})"?`, confirmText: 'Deactivate', isDestructive: true }
      }).afterClosed().subscribe((ok) => { if (ok) execute(); });
    } else execute();
  }
}
