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
import { LookupItem, WarehouseDto } from '../../../core/models/master.model';
import { MasterService } from '../../../core/services/master.service';
import { UserService } from '../../../core/services/user.service';
import { ConfirmDialogComponent } from '../../../shared/components/confirm-dialog/confirm-dialog.component';

@Component({
  selector: 'app-warehouses',
  standalone: true,
  imports: [
    CommonModule, DecimalPipe, FormsModule, ReactiveFormsModule,
    MatCardModule, MatTableModule, MatPaginatorModule, MatButtonModule, MatIconModule,
    MatFormFieldModule, MatInputModule, MatSelectModule, MatProgressBarModule, MatDialogModule
  ],
  templateUrl: './warehouses.component.html',
  styleUrl: '../../../shared/styles/_master-page.scss'
})
export class WarehousesComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly masterService = inject(MasterService);
  private readonly userService = inject(UserService);
  private readonly dialog = inject(MatDialog);

  protected readonly displayedColumns = ['warehouseCode', 'warehouseName', 'location', 'capacity', 'godownCount', 'status', 'actions'];
  protected readonly items = signal<WarehouseDto[]>([]);
  protected readonly units = signal<LookupItem[]>([]);
  protected readonly users = signal<LookupItem[]>([]);
  protected readonly totalCount = signal(0);
  protected readonly isLoading = signal(true);
  protected readonly isSaving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly successMessage = signal<string | null>(null);
  protected readonly formMode = signal<'closed' | 'create' | 'edit' | 'view'>('closed');
  protected readonly selectedId = signal<number | null>(null);

  protected search = '';
  protected statusFilter: '' | 'true' | 'false' = '';
  protected page = 1;
  protected pageSize = 10;

  protected readonly form = this.fb.nonNullable.group({
    warehouseCode: ['', [Validators.maxLength(30)]],
    warehouseName: ['', [Validators.required, Validators.maxLength(150)]],
    wdraRegNo: [''],
    licenseValidTill: [''],
    managerUserId: [null as number | null],
    contactPhone: [''],
    addressLine1: ['', [Validators.required, Validators.maxLength(250)]],
    addressLine2: [''],
    city: ['', [Validators.required, Validators.maxLength(100)]],
    district: [''],
    state: ['', [Validators.required, Validators.maxLength(100)]],
    pincode: ['', [Validators.required, Validators.maxLength(10)]],
    totalCapacity: [0, [Validators.required, Validators.min(0)]],
    capacityUnitId: [0, [Validators.required, Validators.min(1)]]
  });

  ngOnInit(): void {
    this.masterService.getLookup('units').subscribe({ next: (res) => this.units.set(res.data || []), error: () => undefined });
    this.userService.getLookup().subscribe({ next: (res) => this.users.set(res.data || []), error: () => undefined });
    this.load();
  }

  protected load(): void {
    this.isLoading.set(true); this.errorMessage.set(null);
    this.masterService.getPaged<WarehouseDto>('warehouses', {
      search: this.search, isActive: this.statusFilter === '' ? null : this.statusFilter === 'true',
      page: this.page, pageSize: this.pageSize
    }).subscribe({
      next: (res) => { this.isLoading.set(false); this.items.set(res.data?.items || []); this.totalCount.set(res.data?.totalCount || 0); },
      error: (err: HttpErrorResponse) => { this.isLoading.set(false); this.items.set([]); this.errorMessage.set(err.error?.message || 'Unable to load warehouses.'); }
    });
  }

  protected onSearch(): void { this.page = 1; this.load(); }
  protected onPage(e: PageEvent): void { this.page = e.pageIndex + 1; this.pageSize = e.pageSize; this.load(); }

  protected openCreate(): void {
    this.selectedId.set(null); this.formMode.set('create'); this.form.enable();
    this.form.reset({
      warehouseCode: '', warehouseName: '', wdraRegNo: '', licenseValidTill: '', managerUserId: null,
      contactPhone: '', addressLine1: '', addressLine2: '', city: '', district: '', state: '', pincode: '',
      totalCapacity: 0, capacityUnitId: 0
    });
    this.errorMessage.set(null); this.successMessage.set(null);
    this.masterService.getNextCode('warehouses').subscribe({
      next: (res) => {
        if (this.formMode() === 'create') {
          this.form.controls.warehouseCode.setValue(res.data || '');
        }
      },
      error: () => undefined
    });
  }

  protected openRecord(row: WarehouseDto, mode: 'edit' | 'view'): void {
    this.selectedId.set(row.warehouseId); this.formMode.set(mode);
    this.form.reset({
      warehouseCode: row.warehouseCode, warehouseName: row.warehouseName, wdraRegNo: row.wdraRegNo || '',
      licenseValidTill: row.licenseValidTill || '', managerUserId: row.managerUserId ?? null,
      contactPhone: row.contactPhone || '', addressLine1: row.addressLine1, addressLine2: row.addressLine2 || '',
      city: row.city, district: row.district || '', state: row.state, pincode: row.pincode,
      totalCapacity: row.totalCapacity, capacityUnitId: row.capacityUnitId
    });
    if (mode === 'view') this.form.disable(); else this.form.enable();
    this.errorMessage.set(null); this.successMessage.set(null);
  }

  protected save(): void {
    if (this.form.invalid || this.isSaving()) { this.form.markAllAsTouched(); return; }
    this.isSaving.set(true); this.errorMessage.set(null); this.successMessage.set(null);
    const raw = this.form.getRawValue();
    const payload = { ...raw, licenseValidTill: raw.licenseValidTill || null };
    const id = this.selectedId();
    const obs = id
      ? this.masterService.update<WarehouseDto>('warehouses', id, payload)
      : this.masterService.create<WarehouseDto>('warehouses', payload);
    obs.subscribe({
      next: (res) => { this.isSaving.set(false); this.formMode.set('closed'); this.successMessage.set(res.message || 'Warehouse saved.'); this.load(); },
      error: (err: HttpErrorResponse) => { this.isSaving.set(false); this.errorMessage.set(err.error?.message || 'Unable to save warehouse.'); }
    });
  }

  protected toggleStatus(row: WarehouseDto): void {
    const nextState = !row.isActive;
    const execute = () => this.masterService.updateStatus<WarehouseDto>('warehouses', row.warehouseId, nextState).subscribe({
      next: () => { this.successMessage.set(`${row.warehouseName} ${nextState ? 'activated' : 'deactivated'}.`); this.load(); },
      error: (err: HttpErrorResponse) => this.errorMessage.set(err.error?.message || 'Failed to update status.')
    });
    if (!nextState) {
      this.dialog.open(ConfirmDialogComponent, {
        data: { title: 'Deactivate Warehouse', message: `Deactivate "${row.warehouseName} (${row.warehouseCode})"?`, confirmText: 'Deactivate', isDestructive: true }
      }).afterClosed().subscribe((ok) => { if (ok) execute(); });
    } else execute();
  }
}
