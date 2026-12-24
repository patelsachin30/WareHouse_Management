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
import { LookupItem, StackDto } from '../../../core/models/master.model';
import { MasterService } from '../../../core/services/master.service';
import { ConfirmDialogComponent } from '../../../shared/components/confirm-dialog/confirm-dialog.component';

@Component({
  selector: 'app-stacks',
  standalone: true,
  imports: [
    CommonModule, DecimalPipe, FormsModule, ReactiveFormsModule,
    MatCardModule, MatTableModule, MatPaginatorModule, MatButtonModule, MatIconModule,
    MatFormFieldModule, MatInputModule, MatSelectModule, MatProgressBarModule, MatDialogModule
  ],
  templateUrl: './stacks.component.html',
  styleUrl: '../../../shared/styles/_master-page.scss'
})
export class StacksComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly masterService = inject(MasterService);
  private readonly dialog = inject(MatDialog);

  protected readonly displayedColumns = ['stackCode', 'stackName', 'location', 'bags', 'weight', 'stackStatus', 'status', 'actions'];
  protected readonly items = signal<StackDto[]>([]);
  protected readonly warehouses = signal<LookupItem[]>([]);
  protected readonly godownsFilterList = signal<LookupItem[]>([]);
  protected readonly godownsFormList = signal<LookupItem[]>([]);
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
  protected godownFilter: number | null = null;
  protected statusFilter: '' | 'true' | 'false' = '';
  protected page = 1;
  protected pageSize = 10;

  protected readonly form = this.fb.nonNullable.group({
    warehouseId: [0, [Validators.required, Validators.min(1)]],
    godownId: [0, [Validators.required, Validators.min(1)]],
    stackCode: ['', [Validators.maxLength(30)]],
    stackName: ['', [Validators.required, Validators.maxLength(100)]],
    rowNo: [''],
    columnNo: [''],
    maxBags: [1000, [Validators.required, Validators.min(1)]],
    maxWeight: [500, [Validators.required, Validators.min(0.001)]],
    capacityUnitId: [0, [Validators.required, Validators.min(1)]],
    stackStatus: ['EMPTY' as 'EMPTY' | 'PARTIAL' | 'FULL' | 'BLOCKED' | 'FUMIGATION', [Validators.required]]
  });

  private codeRequestSeq = 0;

  ngOnInit(): void {
    this.masterService.getLookup('warehouses').subscribe({ next: (res) => this.warehouses.set(res.data || []), error: () => undefined });
    this.masterService.getLookup('units').subscribe({ next: (res) => this.units.set(res.data || []), error: () => undefined });
    this.loadFilterGodowns(null);
    this.load();
  }

  protected onWarehouseFilterChange(): void {
    this.godownFilter = null;
    this.loadFilterGodowns(this.warehouseFilter);
    this.onSearch();
  }

  protected onFormWarehouseChange(warehouseId: number): void {
    this.form.controls.godownId.setValue(0);
    if (this.formMode() === 'create') {
      this.form.controls.stackCode.setValue('');
    }
    this.loadFormGodowns(warehouseId, this.formMode() === 'create');
  }

  protected onFormGodownChange(godownId: number): void {
    if (this.formMode() === 'create') {
      this.fetchNextCode(godownId);
    }
  }

  private loadFilterGodowns(warehouseId: number | null): void {
    this.masterService.getLookup('godowns', warehouseId ? { warehouseId } : undefined)
      .subscribe({ next: (res) => this.godownsFilterList.set(res.data || []), error: () => undefined });
  }

  private loadFormGodowns(warehouseId: number | null, autoSelectFirst = false): void {
    if (!warehouseId) { this.godownsFormList.set([]); return; }
    this.masterService.getLookup('godowns', { warehouseId })
      .subscribe({
        next: (res) => {
          const list = res.data || [];
          this.godownsFormList.set(list);
          if (autoSelectFirst && this.formMode() === 'create' && list.length > 0) {
            this.form.controls.godownId.setValue(list[0].id);
            this.fetchNextCode(list[0].id);
          }
        },
        error: () => undefined
      });
  }

  private fetchNextCode(godownId: number): void {
    if (!godownId) {
      this.form.controls.stackCode.setValue('');
      return;
    }
    const seq = ++this.codeRequestSeq;
    this.masterService.getNextCode('stacks', { godownId }).subscribe({
      next: (res) => {
        if (seq === this.codeRequestSeq && this.formMode() === 'create') {
          this.form.controls.stackCode.setValue(res.data || '');
        }
      },
      error: () => undefined
    });
  }

  protected load(): void {
    this.isLoading.set(true); this.errorMessage.set(null);
    this.masterService.getPaged<StackDto>('stacks', {
      search: this.search,
      warehouseId: this.warehouseFilter,
      godownId: this.godownFilter,
      isActive: this.statusFilter === '' ? null : this.statusFilter === 'true',
      page: this.page, pageSize: this.pageSize
    }).subscribe({
      next: (res) => { this.isLoading.set(false); this.items.set(res.data?.items || []); this.totalCount.set(res.data?.totalCount || 0); },
      error: (err: HttpErrorResponse) => { this.isLoading.set(false); this.items.set([]); this.errorMessage.set(err.error?.message || 'Unable to load stacks.'); }
    });
  }

  protected onSearch(): void { this.page = 1; this.load(); }
  protected onPage(e: PageEvent): void { this.page = e.pageIndex + 1; this.pageSize = e.pageSize; this.load(); }

  protected openCreate(): void {
    this.selectedId.set(null); this.formMode.set('create'); this.form.enable(); this.godownsFormList.set([]);
    const defaultWhId = this.warehouses()[0]?.id ?? 0;
    this.form.reset({
      warehouseId: defaultWhId, godownId: 0, stackCode: '', stackName: '', rowNo: '', columnNo: '',
      maxBags: 1000, maxWeight: 500, capacityUnitId: 0, stackStatus: 'EMPTY'
    });
    this.errorMessage.set(null); this.successMessage.set(null);
    if (defaultWhId > 0) {
      this.loadFormGodowns(defaultWhId, true);
    }
  }

  protected openRecord(row: StackDto, mode: 'edit' | 'view'): void {
    this.selectedId.set(row.stackId); this.formMode.set(mode);
    this.loadFormGodowns(row.warehouseId);
    this.form.reset({
      warehouseId: row.warehouseId, godownId: row.godownId, stackCode: row.stackCode, stackName: row.stackName,
      rowNo: row.rowNo || '', columnNo: row.columnNo || '', maxBags: row.maxBags, maxWeight: row.maxWeight,
      capacityUnitId: row.capacityUnitId, stackStatus: row.stackStatus
    });
    if (mode === 'view') this.form.disable(); else this.form.enable();
    this.errorMessage.set(null); this.successMessage.set(null);
  }

  protected save(): void {
    if (this.form.invalid || this.isSaving()) { this.form.markAllAsTouched(); return; }
    this.isSaving.set(true); this.errorMessage.set(null); this.successMessage.set(null);
    const id = this.selectedId();
    const obs = id
      ? this.masterService.update<StackDto>('stacks', id, this.form.getRawValue())
      : this.masterService.create<StackDto>('stacks', this.form.getRawValue());
    obs.subscribe({
      next: (res) => { this.isSaving.set(false); this.formMode.set('closed'); this.successMessage.set(res.message || 'Stack saved.'); this.load(); },
      error: (err: HttpErrorResponse) => { this.isSaving.set(false); this.errorMessage.set(err.error?.message || 'Unable to save stack.'); }
    });
  }

  protected toggleStatus(row: StackDto): void {
    const nextState = !row.isActive;
    const execute = () => this.masterService.updateStatus<StackDto>('stacks', row.stackId, nextState).subscribe({
      next: () => { this.successMessage.set(`Stack ${row.stackCode} ${nextState ? 'activated' : 'deactivated'}.`); this.load(); },
      error: (err: HttpErrorResponse) => this.errorMessage.set(err.error?.message || 'Failed to update status.')
    });
    if (!nextState) {
      this.dialog.open(ConfirmDialogComponent, {
        data: { title: 'Deactivate Stack', message: `Deactivate stack "${row.stackName} (${row.stackCode})"?`, confirmText: 'Deactivate', isDestructive: true }
      }).afterClosed().subscribe((ok) => { if (ok) execute(); });
    } else execute();
  }
}
