import { CommonModule, DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatDialog, MatDialogModule } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { GodownDto, LookupItem } from '../../../core/models/master.model';
import { MasterService } from '../../../core/services/master.service';
import { ConfirmDialogComponent } from '../../../shared/components/confirm-dialog/confirm-dialog.component';

@Component({
  selector: 'app-godowns',
  standalone: true,
  imports: [
    CommonModule, DecimalPipe, FormsModule, ReactiveFormsModule,
    MatCardModule, MatTableModule, MatPaginatorModule, MatButtonModule, MatIconModule,
    MatFormFieldModule, MatInputModule, MatSelectModule, MatCheckboxModule, MatProgressBarModule, MatDialogModule
  ],
  templateUrl: './godowns.component.html',
  styleUrl: '../../../shared/styles/_master-page.scss'
})
export class GodownsComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly masterService = inject(MasterService);
  private readonly dialog = inject(MatDialog);

  protected readonly displayedColumns = ['godownCode', 'godownName', 'warehouseName', 'capacity', 'stackCount', 'status', 'actions'];
  protected readonly items = signal<GodownDto[]>([]);
  protected readonly warehouses = signal<LookupItem[]>([]);
  protected readonly units = signal<LookupItem[]>([]);
  protected readonly totalCount = signal(0);
  protected readonly isLoading = signal(true);
  protected readonly isSaving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly successMessage = signal<string | null>(null);
  protected readonly formMode = signal<'closed' | 'create' | 'edit' | 'view'>('closed');
  protected readonly selectedId = signal<number | null>(null);

  protected search = '';
  protected warehouseFilter: number | null = null;
  protected statusFilter: '' | 'true' | 'false' = '';
  protected page = 1;
  protected pageSize = 10;

  protected readonly form = this.fb.nonNullable.group({
    warehouseId: [0, [Validators.required, Validators.min(1)]],
    godownCode: ['', [Validators.maxLength(30)]],
    godownName: ['', [Validators.required, Validators.maxLength(150)]],
    godownType: ['COVERED' as 'COVERED' | 'OPEN_PLINTH' | 'SILO' | 'COLD_STORAGE', [Validators.required]],
    lengthFt: [null as number | null],
    widthFt: [null as number | null],
    heightFt: [null as number | null],
    totalCapacity: [0, [Validators.required, Validators.min(0.001)]],
    capacityUnitId: [0, [Validators.required, Validators.min(1)]],
    isFumigated: [false],
    lastFumigationDate: ['']
  });

  private codeRequestSeq = 0;

  ngOnInit(): void {
    this.masterService.getLookup('warehouses').subscribe({ next: (res) => this.warehouses.set(res.data || []), error: () => undefined });
    this.masterService.getLookup('units').subscribe({ next: (res) => this.units.set(res.data || []), error: () => undefined });
    this.load();
  }

  protected load(): void {
    this.isLoading.set(true); this.errorMessage.set(null);
    this.masterService.getPaged<GodownDto>('godowns', {
      search: this.search,
      warehouseId: this.warehouseFilter,
      isActive: this.statusFilter === '' ? null : this.statusFilter === 'true',
      page: this.page, pageSize: this.pageSize
    }).subscribe({
      next: (res) => { this.isLoading.set(false); this.items.set(res.data?.items || []); this.totalCount.set(res.data?.totalCount || 0); },
      error: (err: HttpErrorResponse) => { this.isLoading.set(false); this.items.set([]); this.errorMessage.set(err.error?.message || 'Unable to load godowns.'); }
    });
  }

  protected onSearch(): void { this.page = 1; this.load(); }
  protected onPage(e: PageEvent): void { this.page = e.pageIndex + 1; this.pageSize = e.pageSize; this.load(); }

  protected openCreate(): void {
    this.selectedId.set(null); this.formMode.set('create'); this.form.enable();
    const defaultWhId = this.warehouses()[0]?.id ?? 0;
    this.form.reset({
      warehouseId: defaultWhId, godownCode: '', godownName: '', godownType: 'COVERED',
      lengthFt: null, widthFt: null, heightFt: null, totalCapacity: 0,
      capacityUnitId: 0, isFumigated: false, lastFumigationDate: ''
    });
    this.errorMessage.set(null); this.successMessage.set(null);
    if (defaultWhId > 0) {
      this.fetchNextCode(defaultWhId);
    }
  }

  protected onFormWarehouseChange(warehouseId: number): void {
    if (this.formMode() === 'create') {
      this.fetchNextCode(warehouseId);
    }
  }

  private fetchNextCode(warehouseId: number): void {
    if (!warehouseId) {
      this.form.controls.godownCode.setValue('');
      return;
    }
    const seq = ++this.codeRequestSeq;
    this.masterService.getNextCode('godowns', { warehouseId }).subscribe({
      next: (res) => {
        if (seq === this.codeRequestSeq && this.formMode() === 'create') {
          this.form.controls.godownCode.setValue(res.data || '');
        }
      },
      error: () => undefined
    });
  }

  protected openRecord(row: GodownDto, mode: 'edit' | 'view'): void {
    this.selectedId.set(row.godownId); this.formMode.set(mode);
    this.form.reset({
      warehouseId: row.warehouseId, godownCode: row.godownCode, godownName: row.godownName,
      godownType: row.godownType, lengthFt: row.lengthFt ?? null, widthFt: row.widthFt ?? null,
      heightFt: row.heightFt ?? null, totalCapacity: row.totalCapacity, capacityUnitId: row.capacityUnitId,
      isFumigated: row.isFumigated, lastFumigationDate: row.lastFumigationDate || ''
    });
    if (mode === 'view') this.form.disable(); else this.form.enable();
    this.errorMessage.set(null); this.successMessage.set(null);
  }

  protected save(): void {
    if (this.form.invalid || this.isSaving()) { this.form.markAllAsTouched(); return; }
    this.isSaving.set(true); this.errorMessage.set(null); this.successMessage.set(null);
    const raw = this.form.getRawValue();
    const payload = { ...raw, lastFumigationDate: raw.lastFumigationDate || null };
    const id = this.selectedId();
    const obs = id
      ? this.masterService.update<GodownDto>('godowns', id, payload)
      : this.masterService.create<GodownDto>('godowns', payload);
    obs.subscribe({
      next: (res) => { this.isSaving.set(false); this.formMode.set('closed'); this.successMessage.set(res.message || 'Godown saved.'); this.load(); },
      error: (err: HttpErrorResponse) => { this.isSaving.set(false); this.errorMessage.set(err.error?.message || 'Unable to save godown.'); }
    });
  }

  protected toggleStatus(row: GodownDto): void {
    const nextState = !row.isActive;
    const execute = () => this.masterService.updateStatus<GodownDto>('godowns', row.godownId, nextState).subscribe({
      next: () => { this.successMessage.set(`${row.godownName} ${nextState ? 'activated' : 'deactivated'}.`); this.load(); },
      error: (err: HttpErrorResponse) => this.errorMessage.set(err.error?.message || 'Failed to update status.')
    });
    if (!nextState) {
      this.dialog.open(ConfirmDialogComponent, {
        data: { title: 'Deactivate Godown', message: `Deactivate "${row.godownName} (${row.godownCode})"?`, confirmText: 'Deactivate', isDestructive: true }
      }).afterClosed().subscribe((ok) => { if (ok) execute(); });
    } else execute();
  }
}
