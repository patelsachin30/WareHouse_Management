import { CommonModule, DatePipe } from '@angular/common';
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
import {
  PlatformOrganization,
  PlatformSummary
} from '../../core/models/platform.model';
import { PlatformService } from '../../core/services/platform.service';

@Component({
  selector: 'app-platform-organizations',
  standalone: true,
  imports: [
    CommonModule, DatePipe, FormsModule, ReactiveFormsModule,
    MatCardModule, MatTableModule, MatPaginatorModule, MatButtonModule, MatIconModule,
    MatFormFieldModule, MatInputModule, MatSelectModule, MatCheckboxModule, MatProgressBarModule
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
    'primaryAdmin',
    'status',
    'actions'
  ];

  protected readonly summary = signal<PlatformSummary>({
    totalOrganizations: 0,
    activeOrganizations: 0,
    suspendedOrganizations: 0,
    totalWarehouses: 0,
    totalUsers: 0
  });
  protected readonly items = signal<PlatformOrganization[]>([]);
  protected readonly totalCount = signal(0);
  protected readonly isLoading = signal(true);
  protected readonly isSaving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly successMessage = signal<string | null>(null);
  protected readonly hidePassword = signal(true);

  protected readonly mode = signal<'closed' | 'create' | 'edit' | 'resetPassword'>('closed');
  protected readonly selectedOrg = signal<PlatformOrganization | null>(null);

  protected search = '';
  protected statusFilter = '';
  protected planFilter = '';
  protected page = 1;
  protected pageSize = 10;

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
    subscriptionPlan: ['STARTER' as 'TRIAL' | 'STARTER' | 'PROFESSIONAL' | 'ENTERPRISE', [Validators.required]],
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
    subscriptionPlan: ['STARTER' as 'TRIAL' | 'STARTER' | 'PROFESSIONAL' | 'ENTERPRISE', [Validators.required]],
    subscriptionStatus: ['ACTIVE' as 'ACTIVE' | 'SUSPENDED' | 'EXPIRED' | 'CANCELLED', [Validators.required]],
    maxWarehouses: [1, [Validators.required, Validators.min(1), Validators.max(500)]],
    isActive: [true]
  });

  protected readonly resetPasswordForm = this.fb.nonNullable.group({
    newPassword: ['', [Validators.required, Validators.minLength(8), Validators.maxLength(100)]]
  });

  ngOnInit(): void {
    this.loadSummary();
    this.load();
  }

  protected loadSummary(): void {
    this.platformService.getSummary().subscribe({
      next: (res) => { if (res.data) this.summary.set(res.data); },
      error: () => undefined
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

  protected openOnboard(): void {
    this.selectedOrg.set(null);
    this.mode.set('create');
    this.errorMessage.set(null);
    this.successMessage.set(null);
    this.hidePassword.set(true);
    this.onboardForm.reset({
      organizationCode: '', organizationName: '', legalName: '',
      gstin: '', pan: '', wdraLicenseNo: '', email: '', phone: '',
      addressLine1: '', addressLine2: '', city: '', state: '', pincode: '',
      subscriptionPlan: 'STARTER', maxWarehouses: 1,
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
    this.editForm.reset({
      organizationName: org.organizationName,
      legalName: org.legalName,
      email: org.email,
      phone: org.phone,
      subscriptionPlan: org.subscriptionPlan,
      subscriptionStatus: org.subscriptionStatus,
      maxWarehouses: org.maxWarehouses,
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
        this.load();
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

    this.platformService.update(org.organizationId, this.editForm.getRawValue()).subscribe({
      next: (res) => {
        this.isSaving.set(false);
        this.mode.set('closed');
        this.successMessage.set(res.message || 'Organization updated.');
        this.loadSummary();
        this.load();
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
      },
      error: (err: HttpErrorResponse) => {
        this.isSaving.set(false);
        this.errorMessage.set(err.error?.message || 'Unable to reset admin password.');
      }
    });
  }
}
