import { CommonModule, DatePipe, DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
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
import { MatTabsModule } from '@angular/material/tabs';
import {
  PlatformAuditLog,
  PlatformOrganization,
  PlatformSummary,
  PlatformWarehouseStock,
  SubscriptionPlan
} from '../../core/models/platform.model';
import { PlatformService } from '../../core/services/platform.service';

@Component({
  selector: 'app-platform-organizations',
  standalone: true,
  imports: [
    CommonModule, DatePipe, DecimalPipe, FormsModule, ReactiveFormsModule,
    MatCardModule, MatTableModule, MatPaginatorModule, MatButtonModule, MatIconModule,
    MatFormFieldModule, MatInputModule, MatSelectModule, MatCheckboxModule, MatProgressBarModule,
    MatTabsModule
  ],
  templateUrl: './platform-organizations.component.html',
  styleUrls: ['../../shared/styles/_master-page.scss', './platform-organizations.component.scss']
})
export class PlatformOrganizationsComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly platformService = inject(PlatformService);

  protected readonly displayedColumns = [
    'organizationCode',
    'organizationName',
    'location',
    'plan',
    'usage',
    'expiry',
    'primaryAdmin',
    'status',
    'actions'
  ];

  protected readonly planColumns = [
    'planCode',
    'planName',
    'defaultMaxWarehouses',
    'pricing',
    'durationDays',
    'organizationCount',
    'status',
    'actions'
  ];

  protected readonly auditColumns = [
    'performedOn',
    'actionType',
    'targetCode',
    'details',
    'performedByEmail'
  ];

  protected readonly stockColumns = [
    'organization',
    'warehouse',
    'totalCapacityQtl',
    'occupiedStockQtl',
    'availableCapacityQtl',
    'utilization',
    'structure',
    'status'
  ];

  protected readonly summary = signal<PlatformSummary>({
    totalOrganizations: 0,
    activeOrganizations: 0,
    suspendedOrganizations: 0,
    totalWarehouses: 0,
    totalUsers: 0
  });
  protected readonly items = signal<PlatformOrganization[]>([]);
  protected readonly plans = signal<SubscriptionPlan[]>([]);
  protected readonly activePlans = computed(() => this.plans().filter((p) => p.isActive));
  protected readonly totalCount = signal(0);
  protected readonly isLoading = signal(true);
  protected readonly isLoadingPlans = signal(true);
  protected readonly auditLogs = signal<PlatformAuditLog[]>([]);
  protected readonly auditTotalCount = signal(0);
  protected readonly isLoadingAudit = signal(false);
  protected readonly warehouseStock = signal<PlatformWarehouseStock[]>([]);
  protected readonly isLoadingStock = signal(false);
  protected readonly totalStockCapQtl = computed(() =>
    this.warehouseStock().reduce((sum, w) => sum + (Number(w.totalCapacityQtl) || 0), 0)
  );
  protected readonly totalStockOccupiedQtl = computed(() =>
    this.warehouseStock().reduce((sum, w) => sum + (Number(w.occupiedStockQtl) || 0), 0)
  );
  protected readonly totalStockAvailableQtl = computed(() =>
    this.warehouseStock().reduce((sum, w) => sum + (Number(w.availableCapacityQtl) || 0), 0)
  );
  protected readonly overallUtilizationPct = computed(() => {
    const cap = this.totalStockCapQtl();
    return cap > 0 ? Math.round((this.totalStockOccupiedQtl() / cap) * 10000) / 100 : 0;
  });
  protected readonly isSaving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly successMessage = signal<string | null>(null);
  protected readonly hidePassword = signal(true);

  protected readonly mode = signal<'closed' | 'create' | 'edit' | 'resetPassword'>('closed');
  protected readonly planMode = signal<'closed' | 'create' | 'edit'>('closed');
  protected readonly selectedOrg = signal<PlatformOrganization | null>(null);
  protected readonly selectedPlan = signal<SubscriptionPlan | null>(null);

  protected search = '';
  protected statusFilter = '';
  protected planFilter = '';
  protected page = 1;
  protected pageSize = 10;
  protected auditSearch = '';
  protected auditActionFilter = '';
  protected auditPage = 1;
  protected auditPageSize = 20;
  protected stockSearch = '';
  protected stockOrgFilter: number | null = null;

  protected readonly onboardForm = this.fb.nonNullable.group({
    organizationCode: ['', [Validators.maxLength(30)]],
    organizationName: ['', [Validators.required, Validators.maxLength(200)]],
    legalName: ['', [Validators.required, Validators.maxLength(250)]],
    gstin: ['', [Validators.maxLength(15)]],
    pan: ['', [Validators.maxLength(10)]],
    wdraLicenseNo: ['', [Validators.maxLength(50)]],
    email: ['', [Validators.required, Validators.email, Validators.maxLength(150)]],
    phone: ['', [Validators.required, Validators.maxLength(20)]],
    addressLine1: ['', [Validators.required, Validators.maxLength(250)]],
    addressLine2: [''],
    city: ['', [Validators.required, Validators.maxLength(100)]],
    state: ['', [Validators.required, Validators.maxLength(100)]],
    pincode: ['', [Validators.required, Validators.maxLength(10)]],
    subscriptionPlan: ['STARTER', [Validators.required]],
    subscriptionExpiresOn: [''],
    maxWarehouses: [1, [Validators.required, Validators.min(1), Validators.max(500)]],
    adminFullName: ['', [Validators.required, Validators.maxLength(150)]],
    adminUsername: ['', [Validators.required, Validators.maxLength(60), Validators.pattern(/^[A-Za-z0-9._-]+$/)]],
    adminEmail: ['', [Validators.required, Validators.email, Validators.maxLength(150)]],
    adminMobileNo: ['', [Validators.required, Validators.maxLength(20)]],
    adminPassword: ['', [Validators.required, Validators.minLength(8), Validators.maxLength(100)]]
  });

  protected readonly editForm = this.fb.nonNullable.group({
    organizationName: ['', [Validators.required, Validators.maxLength(200)]],
    legalName: ['', [Validators.required, Validators.maxLength(250)]],
    email: ['', [Validators.required, Validators.email, Validators.maxLength(150)]],
    phone: ['', [Validators.required, Validators.maxLength(20)]],
    subscriptionPlan: ['STARTER', [Validators.required]],
    subscriptionStatus: ['ACTIVE' as 'ACTIVE' | 'SUSPENDED' | 'EXPIRED' | 'CANCELLED', [Validators.required]],
    subscriptionExpiresOn: [''],
    maxWarehouses: [1, [Validators.required, Validators.min(1), Validators.max(500)]],
    isActive: [true]
  });

  protected readonly resetPasswordForm = this.fb.nonNullable.group({
    newPassword: ['', [Validators.required, Validators.minLength(8), Validators.maxLength(100)]]
  });

  protected readonly planForm = this.fb.nonNullable.group({
    planCode: ['', [Validators.required, Validators.maxLength(30), Validators.pattern(/^[A-Za-z0-9_-]+$/)]],
    planName: ['', [Validators.required, Validators.maxLength(100)]],
    description: ['', [Validators.maxLength(300)]],
    defaultMaxWarehouses: [1, [Validators.required, Validators.min(1), Validators.max(500)]],
    monthlyPrice: [0, [Validators.required, Validators.min(0)]],
    annualPrice: [0, [Validators.required, Validators.min(0)]],
    durationDays: [30, [Validators.required, Validators.min(1), Validators.max(3650)]],
    isActive: [true]
  });

  ngOnInit(): void {
    this.loadSummary();
    this.loadPlans();
    this.load();
    this.loadWarehouseStock();
    this.loadAuditLogs();
  }

  protected loadSummary(): void {
    this.platformService.getSummary().subscribe({
      next: (res) => { if (res.data) this.summary.set(res.data); },
      error: () => undefined
    });
  }

  protected loadPlans(): void {
    this.isLoadingPlans.set(true);
    this.platformService.getPlans().subscribe({
      next: (res) => {
        this.isLoadingPlans.set(false);
        const list = res.data || [];
        this.plans.set(list);
        if (this.mode() === 'create' && !this.onboardForm.controls.subscriptionExpiresOn.value) {
          const selected = this.onboardForm.controls.subscriptionPlan.value;
          const match = list.find((p) => p.planCode === selected && p.isActive)
            ?? list.find((p) => p.planCode === 'STARTER' && p.isActive)
            ?? list.find((p) => p.isActive);
          if (match) {
            this.onboardForm.controls.subscriptionPlan.setValue(match.planCode);
            this.onboardForm.controls.maxWarehouses.setValue(match.defaultMaxWarehouses);
            this.onboardForm.controls.subscriptionExpiresOn.setValue(this.computeExpiryDate(match.durationDays));
          }
        }
      },
      error: (err: HttpErrorResponse) => {
        this.isLoadingPlans.set(false);
        this.errorMessage.set(err.error?.message || 'Unable to load subscription plans.');
      }
    });
  }

  protected load(): void {
    this.isLoading.set(true);
    this.errorMessage.set(null);
    this.platformService.getOrganizations({
      search: this.search,
      subscriptionStatus: this.statusFilter,
      subscriptionPlan: this.planFilter,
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
        this.errorMessage.set(err.error?.message || 'Unable to load organizations.');
      }
    });
  }

  protected onSearch(): void {
    this.page = 1;
    this.load();
  }

  protected onPage(e: PageEvent): void {
    this.page = e.pageIndex + 1;
    this.pageSize = e.pageSize;
    this.load();
  }

  protected isExpired(dateStr?: string | null): boolean {
    if (!dateStr) return false;
    const today = new Date();
    today.setHours(0, 0, 0, 0);
    return new Date(dateStr) < today;
  }

  protected onPlanSelectedForOnboard(planCode: string): void {
    const plan = this.plans().find((p) => p.planCode === planCode);
    if (!plan) return;
    this.onboardForm.controls.maxWarehouses.setValue(plan.defaultMaxWarehouses);
    this.onboardForm.controls.subscriptionExpiresOn.setValue(this.computeExpiryDate(plan.durationDays));
  }

  protected onPlanSelectedForEdit(planCode: string): void {
    const plan = this.plans().find((p) => p.planCode === planCode);
    if (!plan) return;
    this.editForm.controls.maxWarehouses.setValue(plan.defaultMaxWarehouses);
    const org = this.selectedOrg();
    if (org && org.subscriptionPlan.toUpperCase() === planCode.toUpperCase()) {
      this.editForm.controls.subscriptionExpiresOn.setValue(org.subscriptionExpiresOn || '');
      return;
    }
    this.editForm.controls.subscriptionExpiresOn.setValue(this.computeExpiryDate(plan.durationDays));
  }

  protected selectedOnboardPlanDuration(): number | null {
    const code = this.onboardForm.controls.subscriptionPlan.value;
    return this.plans().find((p) => p.planCode === code)?.durationDays ?? null;
  }

  protected selectedEditPlanDuration(): number | null {
    const code = this.editForm.controls.subscriptionPlan.value;
    return this.plans().find((p) => p.planCode === code)?.durationDays ?? null;
  }

  private computeExpiryDate(durationDays: number): string {
    const days = Number(durationDays) || 0;
    // Match backend IST (UTC+05:30) date calculation
    const nowIst = new Date(Date.now() + 330 * 60 * 1000);
    nowIst.setUTCDate(nowIst.getUTCDate() + days);
    return nowIst.toISOString().slice(0, 10);
  }

  protected editPlanOptions(): SubscriptionPlan[] {
    const currentCode = this.selectedOrg()?.subscriptionPlan;
    return this.plans().filter((p) => p.isActive || p.planCode === currentCode);
  }

  protected openOnboard(): void {
    this.selectedOrg.set(null);
    this.mode.set('create');
    this.errorMessage.set(null);
    this.successMessage.set(null);
    this.hidePassword.set(true);
    const defaultPlan = this.activePlans().find((p) => p.planCode === 'STARTER') ?? this.activePlans()[0];
    this.onboardForm.reset({
      organizationCode: '', organizationName: '', legalName: '',
      gstin: '', pan: '', wdraLicenseNo: '', email: '', phone: '',
      addressLine1: '', addressLine2: '', city: '', state: '', pincode: '',
      subscriptionPlan: defaultPlan?.planCode || 'STARTER',
      subscriptionExpiresOn: defaultPlan ? this.computeExpiryDate(defaultPlan.durationDays) : '',
      maxWarehouses: defaultPlan?.defaultMaxWarehouses ?? 1,
      adminFullName: '', adminUsername: '', adminEmail: '', adminMobileNo: '', adminPassword: ''
    });
    this.platformService.getNextOrganizationCode().subscribe({
      next: (res) => {
        if (this.mode() === 'create') {
          this.onboardForm.controls.organizationCode.setValue(res.data || '');
        }
      },
      error: () => undefined
    });
  }

  protected openEdit(org: PlatformOrganization): void {
    this.selectedOrg.set(org);
    this.mode.set('edit');
    this.errorMessage.set(null);
    this.successMessage.set(null);
    const currentPlan = this.plans().find((p) => p.planCode.toUpperCase() === org.subscriptionPlan.toUpperCase());
    this.editForm.reset({
      organizationName: org.organizationName,
      legalName: org.legalName,
      email: org.email,
      phone: org.phone,
      subscriptionPlan: org.subscriptionPlan,
      subscriptionStatus: org.subscriptionStatus,
      subscriptionExpiresOn: org.subscriptionExpiresOn || '',
      maxWarehouses: currentPlan?.defaultMaxWarehouses ?? org.maxWarehouses,
      isActive: org.isActive
    });
  }

  protected openResetPassword(org: PlatformOrganization): void {
    this.selectedOrg.set(org);
    this.mode.set('resetPassword');
    this.errorMessage.set(null);
    this.successMessage.set(null);
    this.hidePassword.set(true);
    this.resetPasswordForm.reset({ newPassword: '' });
  }

  protected submitOnboard(): void {
    if (this.onboardForm.invalid || this.isSaving()) {
      this.onboardForm.markAllAsTouched();
      return;
    }
    this.isSaving.set(true);
    this.errorMessage.set(null);
    this.successMessage.set(null);

    const raw = this.onboardForm.getRawValue();
    this.platformService.onboard({
      ...raw,
      organizationCode: raw.organizationCode.trim().toUpperCase(),
      subscriptionExpiresOn: raw.subscriptionExpiresOn || null,
      gstin: raw.gstin?.trim() || null,
      pan: raw.pan?.trim() || null,
      wdraLicenseNo: raw.wdraLicenseNo?.trim() || null,
      addressLine2: raw.addressLine2?.trim() || null
    }).subscribe({
      next: (res) => {
        this.isSaving.set(false);
        this.mode.set('closed');
        const created = res.data;
        this.successMessage.set(
          created
            ? `Organization "${created.organizationName}" onboarded! Login → Org Code: ${created.organizationCode} | Username: ${created.primaryAdminUsername}`
            : (res.message || 'Organization onboarded successfully.')
        );
        this.loadSummary();
        this.loadPlans();
        this.load();
        this.loadAuditLogs();
      },
      error: (err: HttpErrorResponse) => {
        this.isSaving.set(false);
        this.errorMessage.set(err.error?.message || 'Unable to onboard organization.');
      }
    });
  }

  protected submitEdit(): void {
    const org = this.selectedOrg();
    if (!org || this.editForm.invalid || this.isSaving()) {
      this.editForm.markAllAsTouched();
      return;
    }
    this.isSaving.set(true);
    this.errorMessage.set(null);
    this.successMessage.set(null);

    const raw = this.editForm.getRawValue();
    this.platformService.update(org.organizationId, {
      ...raw,
      subscriptionExpiresOn: raw.subscriptionExpiresOn || null
    }).subscribe({
      next: (res) => {
        this.isSaving.set(false);
        this.mode.set('closed');
        this.successMessage.set(res.message || 'Organization updated.');
        this.loadSummary();
        this.loadPlans();
        this.load();
        this.loadAuditLogs();
      },
      error: (err: HttpErrorResponse) => {
        this.isSaving.set(false);
        this.errorMessage.set(err.error?.message || 'Unable to update organization.');
      }
    });
  }

  protected submitResetPassword(): void {
    const org = this.selectedOrg();
    if (!org || this.resetPasswordForm.invalid || this.isSaving()) {
      this.resetPasswordForm.markAllAsTouched();
      return;
    }
    this.isSaving.set(true);
    this.errorMessage.set(null);
    this.successMessage.set(null);

    this.platformService.resetAdminPassword(org.organizationId, this.resetPasswordForm.getRawValue().newPassword).subscribe({
      next: () => {
        this.isSaving.set(false);
        this.mode.set('closed');
        this.successMessage.set(`Admin password reset for "${org.organizationCode}" (${org.primaryAdminUsername || org.primaryAdminEmail}).`);
        this.loadAuditLogs();
      },
      error: (err: HttpErrorResponse) => {
        this.isSaving.set(false);
        this.errorMessage.set(err.error?.message || 'Unable to reset admin password.');
      }
    });
  }

  // Subscription Plan CRUD
  protected openCreatePlan(): void {
    this.selectedPlan.set(null);
    this.planMode.set('create');
    this.errorMessage.set(null);
    this.successMessage.set(null);
    this.planForm.reset({
      planCode: '',
      planName: '',
      description: '',
      defaultMaxWarehouses: 1,
      monthlyPrice: 0,
      annualPrice: 0,
      durationDays: 30,
      isActive: true
    });
  }

  protected openEditPlan(plan: SubscriptionPlan): void {
    this.selectedPlan.set(plan);
    this.planMode.set('edit');
    this.errorMessage.set(null);
    this.successMessage.set(null);
    this.planForm.reset({
      planCode: plan.planCode,
      planName: plan.planName,
      description: plan.description || '',
      defaultMaxWarehouses: plan.defaultMaxWarehouses,
      monthlyPrice: plan.monthlyPrice,
      annualPrice: plan.annualPrice,
      durationDays: plan.durationDays,
      isActive: plan.isActive
    });
  }

  protected submitPlan(): void {
    if (this.planForm.invalid || this.isSaving()) {
      this.planForm.markAllAsTouched();
      return;
    }
    this.isSaving.set(true);
    this.errorMessage.set(null);
    this.successMessage.set(null);

    const raw = this.planForm.getRawValue();
    const payload = {
      ...raw,
      planCode: raw.planCode.trim().toUpperCase(),
      description: raw.description?.trim() || null
    };

    const existing = this.selectedPlan();
    const req$ = existing
      ? this.platformService.updatePlan(existing.planId, payload)
      : this.platformService.createPlan(payload);

    req$.subscribe({
      next: (res) => {
        this.isSaving.set(false);
        this.planMode.set('closed');
        this.successMessage.set(res.message || 'Subscription plan saved.');
        this.loadPlans();
        this.load();
        this.loadAuditLogs();
      },
      error: (err: HttpErrorResponse) => {
        this.isSaving.set(false);
        this.errorMessage.set(err.error?.message || 'Unable to save subscription plan.');
      }
    });
  }

  protected renewOrg(org: PlatformOrganization): void {
    if (this.isSaving()) return;
    this.isSaving.set(true);
    this.errorMessage.set(null);
    this.successMessage.set(null);

    this.platformService.renew(org.organizationId).subscribe({
      next: (res) => {
        this.isSaving.set(false);
        this.successMessage.set(res.message || `Organization "${org.organizationCode}" renewed.`);
        this.loadSummary();
        this.load();
        this.loadAuditLogs();
      },
      error: (err: HttpErrorResponse) => {
        this.isSaving.set(false);
        this.errorMessage.set(err.error?.message || 'Unable to renew organization.');
      }
    });
  }

  protected loadAuditLogs(): void {
    this.isLoadingAudit.set(true);
    this.platformService.getAuditLogs({
      actionType: this.auditActionFilter,
      search: this.auditSearch,
      page: this.auditPage,
      pageSize: this.auditPageSize
    }).subscribe({
      next: (res) => {
        this.isLoadingAudit.set(false);
        this.auditLogs.set(res.data?.items || []);
        this.auditTotalCount.set(res.data?.totalCount || 0);
      },
      error: () => {
        this.isLoadingAudit.set(false);
      }
    });
  }

  protected onAuditSearch(): void {
    this.auditPage = 1;
    this.loadAuditLogs();
  }

  protected onAuditPage(e: PageEvent): void {
    this.auditPage = e.pageIndex + 1;
    this.auditPageSize = e.pageSize;
    this.loadAuditLogs();
  }

  protected loadWarehouseStock(): void {
    this.isLoadingStock.set(true);
    this.platformService.getWarehouseStock({
      organizationId: this.stockOrgFilter,
      search: this.stockSearch
    }).subscribe({
      next: (res) => {
        this.isLoadingStock.set(false);
        this.warehouseStock.set(res.data || []);
      },
      error: (err: HttpErrorResponse) => {
        this.isLoadingStock.set(false);
        this.errorMessage.set(err.error?.message || 'Unable to load warehouse stock summary.');
      }
    });
  }
}
