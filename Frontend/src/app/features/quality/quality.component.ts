import { CommonModule, DatePipe, DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { InwardDto } from '../../core/models/inward.model';
import { LookupItem } from '../../core/models/master.model';
import { QualityTestDto } from '../../core/models/quality-lot.model';
import { AuthService } from '../../core/services/auth.service';
import { InwardService } from '../../core/services/inward.service';
import { MasterService } from '../../core/services/master.service';
import { QualityLotService } from '../../core/services/quality-lot.service';

@Component({
  selector: 'app-quality',
  standalone: true,
  imports: [
    CommonModule, DatePipe, DecimalPipe, FormsModule, ReactiveFormsModule,
    MatCardModule, MatTableModule, MatPaginatorModule, MatButtonModule, MatIconModule,
    MatFormFieldModule, MatInputModule, MatSelectModule, MatCheckboxModule, MatProgressBarModule
  ],
  templateUrl: './quality.component.html',
  styleUrl: '../../shared/styles/_master-page.scss'
})
export class QualityComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly qlService = inject(QualityLotService);
  private readonly inwardService = inject(InwardService);
  private readonly masterService = inject(MasterService);
  private readonly authService = inject(AuthService);

  protected readonly displayedColumns = ['testNo', 'inwardNo', 'metrics', 'grade', 'inspector', 'date'];
  protected readonly items = signal<QualityTestDto[]>([]);
  protected readonly inwards = signal<InwardDto[]>([]);
  protected readonly grains = signal<LookupItem[]>([]);
  protected readonly totalCount = signal(0);
  protected readonly isLoading = signal(true);
  protected readonly isSaving = signal(false);
  protected readonly showForm = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly successMessage = signal<string | null>(null);

  protected grainFilter: number | null = null;
  protected gradeFilter = '';
  protected page = 1;
  protected pageSize = 10;

  protected readonly form = this.fb.nonNullable.group({
    inwardId: [0, [Validators.required, Validators.min(1)]],
    sampleCode: [''],
    sampleWeight: [0.01, [Validators.min(0)]],
    moisturePct: [11.5, [Validators.required, Validators.min(0), Validators.max(100)]],
    foreignMatterPct: [1.0, [Validators.required, Validators.min(0), Validators.max(100)]],
    damagedGrainPct: [1.0, [Validators.required, Validators.min(0), Validators.max(100)]],
    brokenGrainPct: [0, [Validators.min(0), Validators.max(100)]],
    weevilledGrainPct: [0, [Validators.min(0), Validators.max(100)]],
    shrivelledPct: [0, [Validators.min(0), Validators.max(100)]],
    odourStatus: ['NORMAL', [Validators.required]],
    liveInfestation: [false],
    gradeCode: ['FAQ', [Validators.required]],
    testResult: ['PASS', [Validators.required]],
    inspectorName: ['', [Validators.required, Validators.maxLength(150)]],
    inspectionDate: [this.todayIso(), [Validators.required]],
    remarks: ['']
  });

  ngOnInit(): void {
    this.masterService.getLookup('grains').subscribe({ next: (r) => this.grains.set(r.data || []), error: () => undefined });
    this.inwardService.getReadyForLots().subscribe({ next: (r) => this.inwards.set(r.data || []), error: () => undefined });
    this.load();
  }

  protected load(): void {
    this.isLoading.set(true); this.errorMessage.set(null);
    this.qlService.getQualityTests({
      grainId: this.grainFilter,
      gradeCode: this.gradeFilter,
      page: this.page,
      pageSize: this.pageSize
    }).subscribe({
      next: (res) => { this.isLoading.set(false); this.items.set(res.data?.items || []); this.totalCount.set(res.data?.totalCount || 0); },
      error: (err: HttpErrorResponse) => { this.isLoading.set(false); this.items.set([]); this.errorMessage.set(err.error?.message || 'Unable to load quality inspections.'); }
    });
  }

  protected openCreate(): void {
    this.errorMessage.set(null); this.successMessage.set(null);
    this.form.reset({
      inwardId: 0, sampleCode: '', sampleWeight: 0.01,
      moisturePct: 11.5, foreignMatterPct: 1.0, damagedGrainPct: 1.0,
      brokenGrainPct: 0, weevilledGrainPct: 0, shrivelledPct: 0,
      odourStatus: 'NORMAL', liveInfestation: false, gradeCode: 'FAQ', testResult: 'PASS',
      inspectorName: this.authService.currentUser()?.fullName || '',
      inspectionDate: this.todayIso(), remarks: ''
    });
    this.showForm.set(true);
  }

  protected save(): void {
    if (this.form.invalid || this.isSaving()) { this.form.markAllAsTouched(); return; }
    this.isSaving.set(true); this.errorMessage.set(null); this.successMessage.set(null);
    const val = this.form.getRawValue();
    this.qlService.createQualityTest({
      ...val,
      sampleCode: val.sampleCode || null,
      remarks: val.remarks || null,
      inspectionDate: new Date(val.inspectionDate).toISOString()
    }).subscribe({
      next: (res) => {
        this.isSaving.set(false); this.showForm.set(false);
        this.successMessage.set(res.message || 'Quality inspection recorded.');
        this.load();
      },
      error: (err: HttpErrorResponse) => { this.isSaving.set(false); this.errorMessage.set(err.error?.message || 'Unable to save inspection.'); }
    });
  }

  protected onSearch(): void { this.page = 1; this.load(); }
  protected onPage(e: PageEvent): void { this.page = e.pageIndex + 1; this.pageSize = e.pageSize; this.load(); }
  private todayIso(): string { return new Date().toISOString().slice(0, 10); }
}
