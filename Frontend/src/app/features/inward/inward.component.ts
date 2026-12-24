import { CommonModule, DatePipe, DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import {
  FormArray,
  FormBuilder,
  FormsModule,
  ReactiveFormsModule,
  Validators
} from '@angular/forms';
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
import { InwardDto, InwardWeighmentDto } from '../../core/models/inward.model';
import { LookupItem } from '../../core/models/master.model';
import { InwardService } from '../../core/services/inward.service';
import { MasterService } from '../../core/services/master.service';
import { ConfirmDialogComponent } from '../../shared/components/confirm-dialog/confirm-dialog.component';
import { ReasonDialogComponent } from '../../shared/components/reason-dialog/reason-dialog.component';

@Component({
  selector: 'app-inward',
  standalone: true,
  imports: [
    CommonModule,
    DatePipe,
    DecimalPipe,
    FormsModule,
    ReactiveFormsModule,
    MatCardModule,
    MatTableModule,
    MatPaginatorModule,
    MatButtonModule,
    MatIconModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatProgressBarModule,
    MatDialogModule
  ],
  templateUrl: './inward.component.html',
  styleUrls: ['../../shared/styles/_master-page.scss', './inward.component.scss']
})
export class InwardComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly inwardService = inject(InwardService);
  private readonly masterService = inject(MasterService);
  private readonly dialog = inject(MatDialog);

  protected readonly displayedColumns = [
    'inwardNo',
    'traderGrain',
    'vehicle',
    'weights',
    'status',
    'lotReady',
    'actions'
  ];

  protected readonly items = signal<InwardDto[]>([]);
  protected readonly traders = signal<LookupItem[]>([]);
  protected readonly warehouses = signal<LookupItem[]>([]);
  protected readonly grains = signal<LookupItem[]>([]);
  protected readonly units = signal<LookupItem[]>([]);
  protected readonly totalCount = signal(0);
  protected readonly isLoading = signal(true);
  protected readonly isSaving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly successMessage = signal<string | null>(null);
  protected readonly formMode = signal<'closed' | 'create' | 'edit' | 'view'>('closed');
  protected readonly selectedInward = signal<InwardDto | null>(null);
  protected readonly calculatedNetWeight = signal(0);
  protected readonly netWeightError = signal<string | null>(null);

  // Register filters
  protected traderFilter: number | null = null;
  protected vehicleFilter = '';
  protected fromDateFilter = '';
  protected toDateFilter = '';
  protected statusFilter = '';
  protected page = 1;
  protected pageSize = 10;

  protected readonly form = this.fb.nonNullable.group({
    inwardDate: [this.todayIso(), [Validators.required]],
    gateInTime: [this.nowLocalDateTime()],
    traderId: [0, [Validators.required, Validators.min(1)]],
    warehouseId: [0, [Validators.required, Validators.min(1)]],
    grainId: [0, [Validators.required, Validators.min(1)]],
    unitId: [0, [Validators.required, Validators.min(1)]],
    vehicleNo: ['', [Validators.required, Validators.maxLength(30)]],
    vehicleType: [''],
    driverName: ['', [Validators.maxLength(120)]],
    driverMobile: ['', [Validators.maxLength(20)]],
    challanNo: [''],
    challanDate: [''],
    declaredBags: [0, [Validators.min(0)]],
    declaredWeight: [0, [Validators.min(0)]],
    grossWeight: [0, [Validators.required, Validators.min(0)]],
    tareWeight: [0, [Validators.required, Validators.min(0)]],
    bagCount: [0, [Validators.required, Validators.min(0)]],
    remarks: [''],
    weighments: this.fb.array([])
  });

  protected get weighmentsArray(): FormArray {
    return this.form.controls.weighments as FormArray;
  }

  ngOnInit(): void {
    this.masterService.getLookup('traders').subscribe({ next: (r) => this.traders.set(r.data || []), error: () => undefined });
    this.masterService.getLookup('warehouses').subscribe({ next: (r) => this.warehouses.set(r.data || []), error: () => undefined });
    this.masterService.getLookup('grains').subscribe({ next: (r) => this.grains.set(r.data || []), error: () => undefined });
    this.masterService.getLookup('units').subscribe({ next: (r) => this.units.set(r.data || []), error: () => undefined });

    this.form.controls.grossWeight.valueChanges.subscribe(() => this.recalculateNetWeight());
    this.form.controls.tareWeight.valueChanges.subscribe(() => this.recalculateNetWeight());

    this.loadRegister();
  }

  protected loadRegister(): void {
    this.isLoading.set(true);
    this.errorMessage.set(null);

    this.inwardService.getPaged({
      traderId: this.traderFilter,
      vehicleNo: this.vehicleFilter,
      fromDate: this.fromDateFilter,
      toDate: this.toDateFilter,
      status: this.statusFilter,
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
        this.errorMessage.set(err.error?.message || 'Unable to load inward register.');
      }
    });
  }

  protected onSearch(): void {
    this.page = 1;
    this.loadRegister();
  }

  protected clearFilters(): void {
    this.traderFilter = null;
    this.vehicleFilter = '';
    this.fromDateFilter = '';
    this.toDateFilter = '';
    this.statusFilter = '';
    this.page = 1;
    this.loadRegister();
  }

  protected onPage(e: PageEvent): void {
    this.page = e.pageIndex + 1;
    this.pageSize = e.pageSize;
    this.loadRegister();
  }

  protected openCreate(): void {
    this.selectedInward.set(null);
    this.formMode.set('create');
    this.form.enable();
    this.weighmentsArray.clear();
    this.form.reset({
      inwardDate: this.todayIso(),
      gateInTime: this.nowLocalDateTime(),
      traderId: 0,
      warehouseId: 0,
      grainId: 0,
      unitId: 0,
      vehicleNo: '',
      vehicleType: '',
      driverName: '',
      driverMobile: '',
      challanNo: '',
      challanDate: '',
      declaredBags: 0,
      declaredWeight: 0,
      grossWeight: 0,
      tareWeight: 0,
      bagCount: 0,
      remarks: ''
    });
    this.recalculateNetWeight();
    this.clearAlerts();
  }

  protected openRecord(row: InwardDto, mode: 'edit' | 'view'): void {
    this.clearAlerts();
    this.inwardService.getById(row.inwardId).subscribe({
      next: (res) => {
        const detail = res.data;
        if (!detail) return;
        this.selectedInward.set(detail);
        this.formMode.set(mode);
        this.weighmentsArray.clear();

        detail.weighments.forEach((w) => this.addWeighmentRow(w));

        this.form.patchValue({
          inwardDate: detail.inwardDate,
          gateInTime: detail.gateInTime ? this.toLocalDateTimeInput(detail.gateInTime) : this.nowLocalDateTime(),
          traderId: detail.traderId,
          warehouseId: detail.warehouseId,
          grainId: detail.grainId,
          unitId: detail.unitId,
          vehicleNo: detail.vehicleNo,
          vehicleType: detail.vehicleType || '',
          driverName: detail.driverName || '',
          driverMobile: detail.driverMobile || '',
          challanNo: detail.challanNo || '',
          challanDate: detail.challanDate || '',
          declaredBags: detail.declaredBags,
          declaredWeight: detail.declaredWeight,
          grossWeight: detail.grossWeight,
          tareWeight: detail.tareWeight,
          bagCount: detail.actualBags,
          remarks: detail.remarks || ''
        });

        this.recalculateNetWeight();
        if (mode === 'view') this.form.disable(); else this.form.enable();
      },
      error: (err: HttpErrorResponse) => {
        this.errorMessage.set(err.error?.message || 'Unable to load inward details.');
      }
    });
  }

  protected addWeighmentRow(existing?: InwardWeighmentDto): void {
    const group = this.fb.nonNullable.group({
      weighmentStage: [existing?.weighmentStage ?? ('REWEIGH' as const), Validators.required],
      weighbridgeName: [existing?.weighbridgeName ?? ''],
      weighbridgeTicketNo: [existing?.weighbridgeTicketNo ?? ''],
      grossWeight: [existing?.grossWeight ?? 0, [Validators.required, Validators.min(0)]],
      tareWeight: [existing?.tareWeight ?? 0, [Validators.required, Validators.min(0)]],
      bagCount: [existing?.bagCount ?? 0, [Validators.required, Validators.min(0)]],
      gunnyTareWeight: [existing?.gunnyTareWeight ?? 0, [Validators.min(0)]],
      moistureDeductionWeight: [existing?.moistureDeductionWeight ?? 0, [Validators.min(0)]],
      otherDeductionWeight: [existing?.otherDeductionWeight ?? 0, [Validators.min(0)]],
      remarks: [existing?.remarks ?? '']
    });
    this.weighmentsArray.push(group);
  }

  protected removeWeighmentRow(index: number): void {
    this.weighmentsArray.removeAt(index);
  }

  protected rowNetWeight(index: number): number {
    const val = this.weighmentsArray.at(index).getRawValue();
    return Number(
      (
        (Number(val.grossWeight) || 0) -
        (Number(val.tareWeight) || 0) -
        (Number(val.gunnyTareWeight) || 0) -
        (Number(val.moistureDeductionWeight) || 0) -
        (Number(val.otherDeductionWeight) || 0)
      ).toFixed(3)
    );
  }

  protected recalculateNetWeight(): void {
    const gross = Number(this.form.controls.grossWeight.value) || 0;
    const tare = Number(this.form.controls.tareWeight.value) || 0;
    const net = Number((gross - tare).toFixed(3));
    this.calculatedNetWeight.set(net);

    if (gross < 0 || tare < 0) {
      this.netWeightError.set('Gross and Tare weights cannot be negative.');
    } else if (tare > gross) {
      this.netWeightError.set('Tare weight cannot exceed Gross weight (Net Weight cannot be negative).');
    } else {
      this.netWeightError.set(null);
    }
  }

  protected save(submit: boolean): void {
    if (this.form.invalid || this.isSaving()) {
      this.form.markAllAsTouched();
      return;
    }

    this.recalculateNetWeight();
    if (this.netWeightError()) {
      this.errorMessage.set(this.netWeightError());
      return;
    }

    if (submit && this.calculatedNetWeight() <= 0 && this.weighmentsArray.length === 0) {
      this.errorMessage.set('Net weight must be greater than zero before submitting.');
      return;
    }

    this.isSaving.set(true);
    this.clearAlerts();

    const raw = this.form.getRawValue();
    const payload = {
      inwardDate: raw.inwardDate,
      gateInTime: raw.gateInTime ? new Date(raw.gateInTime).toISOString() : null,
      warehouseId: raw.warehouseId,
      traderId: raw.traderId,
      grainId: raw.grainId,
      unitId: raw.unitId,
      vehicleNo: raw.vehicleNo.trim().toUpperCase(),
      vehicleType: raw.vehicleType || null,
      driverName: raw.driverName || null,
      driverMobile: raw.driverMobile || null,
      challanNo: raw.challanNo || null,
      challanDate: raw.challanDate || null,
      declaredBags: Number(raw.declaredBags) || 0,
      declaredWeight: Number(raw.declaredWeight) || 0,
      grossWeight: Number(raw.grossWeight) || 0,
      tareWeight: Number(raw.tareWeight) || 0,
      bagCount: Number(raw.bagCount) || 0,
      remarks: raw.remarks || null,
      submit,
      weighments: this.weighmentsArray.getRawValue() as InwardWeighmentDto[]
    };

    const editingId = this.selectedInward()?.inwardId;
    const obs = editingId
      ? this.inwardService.update(editingId, payload)
      : this.inwardService.create(payload);

    obs.subscribe({
      next: (res) => {
        this.isSaving.set(false);
        this.formMode.set('closed');
        this.successMessage.set(res.message || 'Inward entry saved.');
        this.loadRegister();
      },
      error: (err: HttpErrorResponse) => {
        this.isSaving.set(false);
        this.errorMessage.set(err.error?.message || 'Unable to save inward entry.');
      }
    });
  }

  protected submitFromRow(row: InwardDto): void {
    this.dialog.open(ConfirmDialogComponent, {
      data: {
        title: 'Submit Inward Entry',
        message: `Submit ${row.inwardNo} (${row.actualNetWeight.toFixed(3)} ${row.unitCode})? Once submitted, it becomes available for Lot Creation.`,
        confirmText: 'Submit'
      }
    }).afterClosed().subscribe((ok) => {
      if (!ok) return;
      this.inwardService.submit(row.inwardId).subscribe({
        next: (res) => {
          this.successMessage.set(res.message || 'Inward submitted.');
          this.loadRegister();
        },
        error: (err: HttpErrorResponse) => {
          this.errorMessage.set(err.error?.message || 'Unable to submit inward.');
        }
      });
    });
  }

  protected cancelFromRow(row: InwardDto): void {
    this.dialog.open(ReasonDialogComponent, {
      data: {
        title: `Cancel Inward — ${row.inwardNo}`,
        message: 'Only inwards without active lots can be cancelled.',
        label: 'Cancellation Reason',
        confirmText: 'Cancel Inward',
        minLength: 5,
        required: true
      }
    }).afterClosed().subscribe((reason: string | null) => {
      if (!reason) return;
      this.inwardService.cancel(row.inwardId, reason).subscribe({
        next: (res) => {
          this.successMessage.set(res.message || 'Inward cancelled.');
          this.loadRegister();
        },
        error: (err: HttpErrorResponse) => {
          this.errorMessage.set(err.error?.message || 'Unable to cancel inward.');
        }
      });
    });
  }

  private clearAlerts(): void {
    this.errorMessage.set(null);
    this.successMessage.set(null);
  }

  private todayIso(): string {
    return new Date().toISOString().slice(0, 10);
  }

  private nowLocalDateTime(): string {
    const d = new Date();
    const pad = (n: number) => String(n).padStart(2, '0');
    return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`;
  }

  private toLocalDateTimeInput(iso: string): string {
    const d = new Date(iso);
    const pad = (n: number) => String(n).padStart(2, '0');
    return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`;
  }
}
