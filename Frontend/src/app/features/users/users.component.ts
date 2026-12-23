import { CommonModule, DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { RoleDto } from '../../core/models/role.model';
import { UserListItem } from '../../core/models/user.model';
import { AuthService } from '../../core/services/auth.service';
import { RoleService } from '../../core/services/role.service';
import { UserService } from '../../core/services/user.service';

@Component({
  selector: 'app-users',
  standalone: true,
  imports: [
    CommonModule,
    DatePipe,
    FormsModule,
    ReactiveFormsModule,
    MatCardModule,
    MatTableModule,
    MatButtonModule,
    MatIconModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatProgressBarModule
  ],
  templateUrl: './users.component.html',
  styleUrl: './users.component.scss'
})
export class UsersComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly userService = inject(UserService);
  private readonly roleService = inject(RoleService);
  protected readonly authService = inject(AuthService);

  protected readonly displayedColumns = ['fullName', 'email', 'roleName', 'status', 'lastLoginOn', 'actions'];
  protected readonly users = signal<UserListItem[]>([]);
  protected readonly roles = signal<RoleDto[]>([]);
  protected readonly isLoading = signal(true);
  protected readonly isSaving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly successMessage = signal<string | null>(null);
  protected readonly showForm = signal(false);
  protected readonly editingUserId = signal<number | null>(null);
  protected searchTerm = '';

  protected readonly form = this.fb.nonNullable.group({
    fullName: ['', [Validators.required, Validators.maxLength(150)]],
    username: ['', [Validators.required, Validators.maxLength(80)]],
    email: ['', [Validators.required, Validators.email, Validators.maxLength(150)]],
    mobileNo: ['', [Validators.required, Validators.maxLength(20)]],
    roleId: [0, [Validators.required, Validators.min(1)]],
    password: ['', [Validators.minLength(8)]]
  });

  ngOnInit(): void {
    this.loadRoles();
    this.loadUsers();
  }

  protected loadRoles(): void {
    this.roleService.getRoles().subscribe({
      next: (res) => this.roles.set(res.data || []),
      error: () => undefined
    });
  }

  protected loadUsers(): void {
    this.isLoading.set(true);
    this.errorMessage.set(null);

    this.userService.getUsers(this.searchTerm).subscribe({
      next: (res) => {
        this.isLoading.set(false);
        this.users.set(res.data || []);
      },
      error: (err: HttpErrorResponse) => {
        this.isLoading.set(false);
        this.users.set([]);
        this.errorMessage.set(err.error?.message || 'Unable to load users from database.');
      }
    });
  }

  protected openCreateForm(): void {
    this.editingUserId.set(null);
    this.successMessage.set(null);
    this.errorMessage.set(null);
    this.form.reset({ fullName: '', username: '', email: '', mobileNo: '', roleId: 0, password: '' });
    this.form.controls.username.enable();
    this.form.controls.password.setValidators([Validators.required, Validators.minLength(8)]);
    this.form.controls.password.updateValueAndValidity();
    this.showForm.set(true);
  }

  protected openEditForm(user: UserListItem): void {
    this.editingUserId.set(user.userId);
    this.successMessage.set(null);
    this.errorMessage.set(null);
    this.form.reset({
      fullName: user.fullName,
      username: user.username,
      email: user.email,
      mobileNo: user.mobileNo,
      roleId: user.roleId,
      password: ''
    });
    this.form.controls.username.disable();
    this.form.controls.password.clearValidators();
    this.form.controls.password.updateValueAndValidity();
    this.showForm.set(true);
  }

  protected saveUser(): void {
    if (this.form.invalid || this.isSaving()) {
      this.form.markAllAsTouched();
      return;
    }

    this.isSaving.set(true);
    this.errorMessage.set(null);
    this.successMessage.set(null);
    const val = this.form.getRawValue();
    const editingId = this.editingUserId();

    const obs = editingId
      ? this.userService.updateUser(editingId, {
          roleId: val.roleId,
          email: val.email,
          mobileNo: val.mobileNo,
          fullName: val.fullName
        })
      : this.userService.createUser({
          roleId: val.roleId,
          username: val.username,
          email: val.email,
          mobileNo: val.mobileNo,
          fullName: val.fullName,
          password: val.password
        });

    obs.subscribe({
      next: (res) => {
        this.isSaving.set(false);
        this.showForm.set(false);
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
    this.userService
      .updateStatus(user.userId, { isActive: !user.isActive, unlockAccount: !user.isActive })
      .subscribe({
        next: () => {
          this.successMessage.set(
            `Account ${!user.isActive ? 'activated' : 'deactivated'} for ${user.fullName}.`
          );
          this.loadUsers();
        },
        error: (err: HttpErrorResponse) => {
          this.errorMessage.set(err.error?.message || 'Failed to update user status.');
        }
      });
  }
}
