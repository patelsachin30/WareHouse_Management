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
import { GrainDto, LookupItem } from '../../../core/models/master.model';
import { MasterService } from '../../../core/services/master.service';
import { ConfirmDialogComponent } from '../../../shared/components/confirm-dialog/confirm-dialog.component';

@Component({
  selector: 'app-grains',
  standalone: true,
  imports: [
    CommonModule, DecimalPipe, FormsModule, ReactiveFormsModule,
    MatCardModule, MatTableModule, MatPaginatorModule, MatButtonModule, MatIconModule,
    MatFormFieldModule, MatInputModule, MatSelectModule, MatProgressBarModule, MatDialogModule
  ],
  templateUrl: './grains.component.html',
  styleUrl: '../../../shared/styles/_master-page.scss'
})
export class GrainsComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly masterService = inject(MasterService);
  private readonly dialog = inject(MatDialog);

  protected readonly displayedColumns = ['grainCode', 'grainName', 'bagWeight', 'moisture', 'rate', 'status', 'actions'];
  protected readonly items = signal<GrainDto[]>([]);
  protected readonly units = signal<LookupItem[]>([]);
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
    grainCode: ['', [Validators.maxLength(30)]],
    grainName: ['', [Validators.required, Validators.maxLength(100)]],
    varietyName: [''],
    hsnCode: [''],
    defaultUnitId: [0, [Validators.required, Validators.min(1)]],
    standardBagWeight: [50, [Validators.required, Validators.min(0.001)]],
    maxAllowedMoisturePct: [12, [Validators.required, Validators.min(0), Validators.max(100)]],
    maxForeignMatterPct: [2, [Validators.required, Validators.min(0), Validators.max(100)]],
    maxDamagedGrainPct: [3, [Validators.required, Validators.min(0), Validators.max(100)]],
    defaultMonthlyRate: [0, [Validators.required, Validators.min(0)]],
    gstPct: [0, [Validators.required, Validators.min(0), Validators.max(100)]],
    shelfLifeDays: [365, [Validators.required, Validators.min(1)]]
  });

  ngOnInit(): void {
    this.masterService.getLookup('units').subscribe({ next: (res) => this.units.set(res.data || []), error: () => undefined });
    this.load();
  }

  protected load(): void {
    this.isLoading.set(true);
    this.errorMessage.set(null);
    this.masterService.getPaged<GrainDto>('grains', {
      search: this.search,
      isActive: this.statusFilter === '' ? null : this.statusFilter === 'true',
      page: this.page,
      pageSize: this.pageSize
    }).subscribe({
      next: (res) => { this.isLoading.set(false); this.items.set(res.data?.items || []); this.totalCount.set(res.data?.totalCount || 0); },
      error: (err: HttpErrorResponse) => { this.isLoading.set(false); this.items.set([]); this.errorMessage.set(err.error?.message || 'Unable to load grains.'); }
    });
  }

  protected onSearch(): void { this.page = 1; this.load(); }
  protected onPage(e: PageEvent): void { this.page = e.pageIndex + 1; this.pageSize = e.pageSize; this.load(); }

  protected openCreate(): void {
    this.selectedId.set(null);
    this.formMode.set('create');
    this.form.enable();
    this.form.reset({
      grainCode: '', grainName: '', varietyName: '', hsnCode: '', defaultUnitId: 0,
      standardBagWeight: 50, maxAllowedMoisturePct: 12, maxForeignMatterPct: 2,
      maxDamagedGrainPct: 3, defaultMonthlyRate: 0, gstPct: 0, shelfLifeDays: 365
    });
    this.errorMessage.set(null); this.successMessage.set(null);
    this.masterService.getNextCode('grains').subscribe({
      next: (res) => {
        if (this.formMode() === 'create') {
          this.form.controls.grainCode.setValue(res.data || '');
        }
      },
      error: () => undefined
    });
  }

  protected openRecord(row: GrainDto, mode: 'edit' | 'view'): void {
    this.selectedId.set(row.grainId);
    this.formMode.set(mode);
    this.form.reset({
      grainCode: row.grainCode, grainName: row.grainName, varietyName: row.varietyName || '', hsnCode: row.hsnCode || '',
      defaultUnitId: row.defaultUnitId, standardBagWeight: row.standardBagWeight,
      maxAllowedMoisturePct: row.maxAllowedMoisturePct, maxForeignMatterPct: row.maxForeignMatterPct,
      maxDamagedGrainPct: row.maxDamagedGrainPct, defaultMonthlyRate: row.defaultMonthlyRate,
      gstPct: row.gstPct, shelfLifeDays: row.shelfLifeDays
    });
    if (mode === 'view') this.form.disable(); else this.form.enable();
    this.errorMessage.set(null); this.successMessage.set(null);
  }

  protected save(): void {
    if (this.form.invalid || this.isSaving()) { this.form.markAllAsTouched(); return; }
    this.isSaving.set(true); this.errorMessage.set(null); this.successMessage.set(null);
    const id = this.selectedId();
    const obs = id
      ? this.masterService.update<GrainDto>('grains', id, this.form.getRawValue())
      : this.masterService.create<GrainDto>('grains', this.form.getRawValue());
    obs.subscribe({
      next: (res) => { this.isSaving.set(false); this.formMode.set('closed'); this.successMessage.set(res.message || 'Grain saved.'); this.load(); },
      error: (err: HttpErrorResponse) => { this.isSaving.set(false); this.errorMessage.set(err.error?.message || 'Unable to save grain.'); }
    });
  }

  protected toggleStatus(row: GrainDto): void {
    const nextState = !row.isActive;
    const execute = () => this.masterService.updateStatus<GrainDto>('grains', row.grainId, nextState).subscribe({
      next: () => { this.successMessage.set(`${row.grainName} ${nextState ? 'activated' : 'deactivated'}.`); this.load(); },
      error: (err: HttpErrorResponse) => this.errorMessage.set(err.error?.message || 'Failed to update status.')
    });
    if (!nextState) {
      this.dialog.open(ConfirmDialogComponent, {
        data: { title: 'Deactivate Grain Commodity', message: `Deactivate "${row.grainName} (${row.grainCode})"?`, confirmText: 'Deactivate', isDestructive: true }
      }).afterClosed().subscribe((ok) => { if (ok) execute(); });
    } else execute();
  }
}
