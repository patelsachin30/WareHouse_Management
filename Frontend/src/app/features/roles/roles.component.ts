import { CommonModule } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { RoleDto, RolePermissionDto } from '../../core/models/role.model';
import { AuthService } from '../../core/services/auth.service';
import { RoleService } from '../../core/services/role.service';

const DEFAULT_MODULES: ReadonlyArray<{ code: string; name: string }> = [
  { code: 'DASHBOARD', name: 'Dashboard' },
  { code: 'MASTERS', name: 'Masters Management' },
  { code: 'INWARD', name: 'Inward & Weighment' },
  { code: 'QUALITY', name: 'Quality Inspection' },
  { code: 'LOTS', name: 'Lots & Allocation' },
  { code: 'RECEIPTS', name: 'Warehouse Receipts' },
  { code: 'OUTWARD', name: 'Outward & Release' },
  { code: 'STOCK', name: 'Stock & Ledger' },
  { code: 'BILLING', name: 'Charges & Payments' },
  { code: 'REPORTS', name: 'Reports Center' },
  { code: 'USERS', name: 'User Management' },
  { code: 'ROLES', name: 'Roles & Permissions' }
];

@Component({
  selector: 'app-roles',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    MatCardModule,
    MatButtonModule,
    MatIconModule,
    MatCheckboxModule,
    MatFormFieldModule,
    MatInputModule,
    MatProgressBarModule
  ],
  templateUrl: './roles.component.html',
  styleUrl: './roles.component.scss'
})
export class RolesComponent implements OnInit {
  private readonly roleService = inject(RoleService);
  protected readonly authService = inject(AuthService);

  protected readonly roles = signal<RoleDto[]>([]);
  protected readonly selectedRole = signal<RoleDto | null>(null);
  protected readonly permissions = signal<RolePermissionDto[]>([]);
  protected readonly isLoading = signal(true);
  protected readonly isSaving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly successMessage = signal<string | null>(null);

  protected newRoleCode = '';
  protected newRoleName = '';
  protected showNewRole = false;

  ngOnInit(): void {
    this.loadRoles();
  }

  protected loadRoles(): void {
    this.isLoading.set(true);
    this.errorMessage.set(null);

    this.roleService.getRoles().subscribe({
      next: (res) => {
        this.isLoading.set(false);
        const list = res.data || [];
        this.roles.set(list);
        if (list.length > 0 && !this.selectedRole()) {
          this.selectRole(list[0]);
        }
      },
      error: (err: HttpErrorResponse) => {
        this.isLoading.set(false);
        this.errorMessage.set(err.error?.message || 'Unable to load roles from database.');
      }
    });
  }

  protected selectRole(role: RoleDto): void {
    this.selectedRole.set(role);
    this.successMessage.set(null);
    this.errorMessage.set(null);

    this.roleService.getPermissions(role.roleId).subscribe({
      next: (res) => {
        const existing = new Map((res.data || []).map((p) => [p.moduleCode, p]));
        const matrix = DEFAULT_MODULES.map((m) => {
          const found = existing.get(m.code);
          return (
            found ?? {
              moduleCode: m.code,
              moduleName: m.name,
              canView: false,
              canCreate: false,
              canEdit: false,
              canDelete: false,
              canApprove: false,
              canCancel: false,
              canExport: false
            }
          );
        });
        this.permissions.set(matrix);
      },
      error: (err: HttpErrorResponse) => {
        this.errorMessage.set(err.error?.message || 'Failed to load role permissions.');
      }
    });
  }

  protected createRole(): void {
    if (!this.newRoleCode.trim() || !this.newRoleName.trim()) {
      this.errorMessage.set('Role code and name are required.');
      return;
    }

    this.roleService
      .createRole({ roleCode: this.newRoleCode.trim(), roleName: this.newRoleName.trim() })
      .subscribe({
        next: () => {
          this.newRoleCode = '';
          this.newRoleName = '';
          this.showNewRole = false;
          this.successMessage.set('Role created successfully.');
          this.loadRoles();
        },
        error: (err: HttpErrorResponse) => {
          this.errorMessage.set(err.error?.message || 'Failed to create role.');
        }
      });
  }

  protected savePermissions(): void {
    const role = this.selectedRole();
    if (!role || this.isSaving()) {
      return;
    }

    this.isSaving.set(true);
    this.errorMessage.set(null);
    this.successMessage.set(null);

    this.roleService.savePermissions(role.roleId, this.permissions()).subscribe({
      next: () => {
        this.isSaving.set(false);
        this.successMessage.set(`Permissions saved for ${role.roleName}.`);
        if (this.authService.currentUser()?.roleId === role.roleId) {
          this.authService.refreshProfile().subscribe({ error: () => undefined });
        }
      },
      error: (err: HttpErrorResponse) => {
        this.isSaving.set(false);
        this.errorMessage.set(err.error?.message || 'Failed to save permissions.');
      }
    });
  }
}
