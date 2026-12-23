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
import { UnitDto } from '../../../core/models/master.model';
import { MasterService } from '../../../core/services/master.service';
import { ConfirmDialogComponent } from '../../../shared/components/confirm-dialog/confirm-dialog.component';

@Component({
  selector: 'app-units',
  standalone: true,
  imports: [
    CommonModule, DecimalPipe, FormsModule, ReactiveFormsModule,
    MatCardModule, MatTableModule, MatPaginatorModule, MatButtonModule, MatIconModule,
    MatFormFieldModule, MatInputModule, MatSelectModule, MatCheckboxModule, MatProgressBarModule, MatDialogModule
  ],
  templateUrl: './units.component.html',
  styleUrl: '../../../shared/styles/_master-page.scss'
})
export class UnitsComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly masterService = inject(MasterService);
  private readonly dialog = inject(MatDialog);

  protected readonly displayedColumns = ['unitCode', 'unitName', 'unitCategory', 'baseFactorKg', 'status', 'actions'];
  protected readonly items = signal<UnitDto[]>([]);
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
    unitCode: ['', [Validators.required, Validators.maxLength(20)]],
    unitName: ['', [Validators.required, Validators.maxLength(80)]],
    unitCategory: ['WEIGHT' as 'WEIGHT' | 'COUNT' | 'VOLUME', [Validators.required]],
    baseFactorKg: [1, [Validators.required, Validators.min(0.001)]],
    decimalPlaces: [3, [Validators.required, Validators.min(0), Validators.max(3)]],
    isBaseUnit: [false]
  });

  ngOnInit(): void { this.load(); }

  protected load(): void {
    this.isLoading.set(true);
    this.errorMessage.set(null);
    this.masterService.getPaged<UnitDto>('units', {
      search: this.search,
      isActive: this.statusFilter === '' ? null : this.statusFilter === 'true',
      page: this.page,
      pageSize: this.pageSize
    }).subscribe({
      next: (res) => {
        this.isLoading.set(false);
        this.items.set(res.data?.items || []);
        this.totalCount.set(res.data?.totalCount || 0);
      },
      error: (err: HttpErrorResponse) => {
        this.isLoading.set(false);
        this.items.set([]);
        this.errorMessage.set(err.error?.message || 'Unable to load units.');
      }
    });
  }

  protected onSearch(): void { this.page = 1; this.load(); }
  protected onPage(e: PageEvent): void { this.page = e.pageIndex + 1; this.pageSize = e.pageSize; this.load(); }

  protected openCreate(): void {
    this.selectedId.set(null);
    this.formMode.set('create');
    this.form.enable();
    this.form.reset({ unitCode: '', unitName: '', unitCategory: 'WEIGHT', baseFactorKg: 1, decimalPlaces: 3, isBaseUnit: false });
    this.clearAlerts();
  }

  protected openRecord(row: UnitDto, mode: 'edit' | 'view'): void {
    this.selectedId.set(row.unitId);
    this.formMode.set(mode);
    this.form.reset({
      unitCode: row.unitCode,
      unitName: row.unitName,
      unitCategory: row.unitCategory,
      baseFactorKg: row.baseFactorKg,
      decimalPlaces: row.decimalPlaces,
      isBaseUnit: row.isBaseUnit
    });
    if (mode === 'view') this.form.disable(); else this.form.enable();
    this.clearAlerts();
  }

  protected save(): void {
    if (this.form.invalid || this.isSaving()) { this.form.markAllAsTouched(); return; }
    this.isSaving.set(true);
    this.clearAlerts();
    const id = this.selectedId();
    const obs = id
      ? this.masterService.update<UnitDto>('units', id, this.form.getRawValue())
      : this.masterService.create<UnitDto>('units', this.form.getRawValue());
    obs.subscribe({
      next: (res) => {
        this.isSaving.set(false);
        this.formMode.set('closed');
        this.successMessage.set(res.message || 'Unit saved.');
        this.load();
      },
      error: (err: HttpErrorResponse) => {
        this.isSaving.set(false);
        this.errorMessage.set(err.error?.message || 'Unable to save unit.');
      }
    });
  }

  protected toggleStatus(row: UnitDto): void {
    const nextState = !row.isActive;
    const execute = () => this.masterService.updateStatus<UnitDto>('units', row.unitId, nextState).subscribe({
      next: () => { this.successMessage.set(`Unit ${row.unitCode} ${nextState ? 'activated' : 'deactivated'}.`); this.load(); },
      error: (err: HttpErrorResponse) => this.errorMessage.set(err.error?.message || 'Failed to update status.')
    });
    if (!nextState) {
      this.dialog.open(ConfirmDialogComponent, {
        data: { title: 'Deactivate Unit', message: `Are you sure you want to deactivate "${row.unitName} (${row.unitCode})"?`, confirmText: 'Deactivate', isDestructive: true }
      }).afterClosed().subscribe((ok) => { if (ok) execute(); });
    } else {
      execute();
    }
  }

  private clearAlerts(): void { this.errorMessage.set(null); this.successMessage.set(null); }
}
