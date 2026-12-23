import { CommonModule, DatePipe } from '@angular/common';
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
import { RoleDto } from '../../core/models/role.model';
import { UserListItem } from '../../core/models/user.model';
import { AuthService } from '../../core/services/auth.service';
import { RoleService } from '../../core/services/role.service';
import { UserService } from '../../core/services/user.service';
import { ConfirmDialogComponent } from '../../shared/components/confirm-dialog/confirm-dialog.component';

@Component({
  selector: 'app-users',
  standalone: true,
  imports: [
    CommonModule, DatePipe, FormsModule, ReactiveFormsModule,
    MatCardModule, MatTableModule, MatPaginatorModule, MatButtonModule, MatIconModule,
    MatFormFieldModule, MatInputModule, MatSelectModule, MatProgressBarModule, MatDialogModule
  ],
  templateUrl: './users.component.html',
  styleUrl: '../../shared/styles/_master-page.scss'
})
export class UsersComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly userService = inject(UserService);
  private readonly roleService = inject(RoleService);
  private readonly dialog = inject(MatDialog);
  protected readonly authService = inject(AuthService);

  protected readonly displayedColumns = ['fullName', 'email', 'roleName', 'status', 'lastLoginOn', 'actions'];
  protected readonly users = signal<UserListItem[]>([]);
  protected readonly roles = signal<RoleDto[]>([]);
  protected readonly totalCount = signal(0);
  protected readonly isLoading = signal(true);
  protected readonly isSaving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly successMessage = signal<string | null>(null);
  protected readonly formMode = signal<'closed' | 'create' | 'edit' | 'view'>('closed');
  protected readonly editingUserId = signal<number | null>(null);

  protected searchTerm = '';
  protected statusFilter: '' | 'true' | 'false' = '';
  protected page = 1;
  protected pageSize = 10;

  protected readonly form = this.fb.nonNullable.group({
    fullName: ['', [Validators.required, Validators.maxLength(150)]],
    username: ['', [Validators.required, Validators.maxLength(80)]],
    email: ['', [Validators.required, Validators.email, Validators.maxLength(150)]],
    mobileNo: ['', [Validators.required, Validators.maxLength(20)]],
    roleId: [0, [Validators.required, Validators.min(1)]],
    password: ['', [Validators.minLength(8)]]
  });

  ngOnInit(): void {
    this.roleService.getRoles().subscribe({ next: (res) => this.roles.set(res.data || []), error: () => undefined });
    this.loadUsers();
  }

  protected loadUsers(): void {
    this.isLoading.set(true);
    this.errorMessage.set(null);

    this.userService.getPagedUsers(
      this.searchTerm,
      this.statusFilter === '' ? null : this.statusFilter === 'true',
      this.page,
      this.pageSize
    ).subscribe({
      next: (res) => {
        this.isLoading.set(false);
        this.users.set(res.data?.items || []);
        this.totalCount.set(res.data?.totalCount || 0);
      },
      error: (err: HttpErrorResponse) => {
        this.isLoading.set(false);
        this.users.set([]);
        this.errorMessage.set(err.error?.message || 'Unable to load users from database.');
      }
    });
  }

  protected onSearch(): void { this.page = 1; this.loadUsers(); }
  protected onPage(e: PageEvent): void { this.page = e.pageIndex + 1; this.pageSize = e.pageSize; this.loadUsers(); }

  protected openCreateForm(): void {
    this.editingUserId.set(null);
    this.formMode.set('create');
    this.successMessage.set(null);
    this.errorMessage.set(null);
    this.form.enable();
    this.form.reset({ fullName: '', username: '', email: '', mobileNo: '', roleId: 0, password: '' });
    this.form.controls.password.setValidators([Validators.required, Validators.minLength(8)]);
    this.form.controls.password.updateValueAndValidity();
  }

  protected openRecord(user: UserListItem, mode: 'edit' | 'view'): void {
    this.editingUserId.set(user.userId);
    this.formMode.set(mode);
    this.successMessage.set(null);
    this.errorMessage.set(null);
    this.form.reset({
      fullName: user.fullName, username: user.username, email: user.email,
      mobileNo: user.mobileNo, roleId: user.roleId, password: ''
    });
    this.form.controls.password.clearValidators();
    this.form.controls.password.updateValueAndValidity();
    if (mode === 'view') {
      this.form.disable();
    } else {
      this.form.enable();
      this.form.controls.username.disable();
    }
  }

  protected saveUser(): void {
    if (this.form.invalid || this.isSaving()) { this.form.markAllAsTouched(); return; }
    this.isSaving.set(true);
    this.errorMessage.set(null);
    this.successMessage.set(null);
    const val = this.form.getRawValue();
    const editingId = this.editingUserId();

    const obs = editingId
      ? this.userService.updateUser(editingId, { roleId: val.roleId, email: val.email, mobileNo: val.mobileNo, fullName: val.fullName })
      : this.userService.createUser({ roleId: val.roleId, username: val.username, email: val.email, mobileNo: val.mobileNo, fullName: val.fullName, password: val.password });

    obs.subscribe({
      next: (res) => {
        this.isSaving.set(false);
        this.formMode.set('closed');
        this.successMessage.set(res.message || 'User saved successfully.');
        this.loadUsers();
      },
      error: (err: HttpErrorResponse) => {
        this.isSaving.set(false);
        this.errorMessage.set(err.error?.message || 'Unable to save user.');
      }
    });
  }

  protected toggleStatus(user: UserListItem): void {
    const nextState = !user.isActive;
    const execute = () => this.userService
      .updateStatus(user.userId, { isActive: nextState, unlockAccount: nextState })
      .subscribe({
        next: () => {
          this.successMessage.set(`Account ${nextState ? 'activated' : 'deactivated'} for ${user.fullName}.`);
          this.loadUsers();
        },
        error: (err: HttpErrorResponse) => this.errorMessage.set(err.error?.message || 'Failed to update user status.')
      });

    if (!nextState) {
      this.dialog.open(ConfirmDialogComponent, {
        data: {
          title: 'Deactivate User',
          message: `Are you sure you want to deactivate "${user.fullName} (${user.username})"? They will no longer be able to sign in.`,
          confirmText: 'Deactivate',
          isDestructive: true
        }
      }).afterClosed().subscribe((ok) => { if (ok) execute(); });
    } else {
      execute();
    }
  }
}
