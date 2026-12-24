import { CommonModule } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AuthService } from '../../../core/services/auth.service';

@Component({
  selector: 'app-login',
  standalone: true,
  imports: [
    CommonModule,
    ReactiveFormsModule,
    RouterLink,
    MatCardModule,
    MatFormFieldModule,
    MatInputModule,
    MatButtonModule,
    MatIconModule,
    MatProgressSpinnerModule
  ],
  templateUrl: './login.component.html',
  styleUrl: './login.component.scss'
})
export class LoginComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly authService = inject(AuthService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  protected readonly hidePassword = signal(true);
  protected readonly isSubmitting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly infoBanner = signal<string | null>(null);

  protected readonly form = this.fb.nonNullable.group({
    organizationCode: ['', [Validators.required, Validators.maxLength(30)]],
    emailOrUsername: ['', [Validators.required, Validators.maxLength(150)]],
    password: ['', [Validators.required, Validators.minLength(6)]]
  });

  ngOnInit(): void {
    const reason = this.route.snapshot.queryParamMap.get('reason');
    if (reason === 'expired') {
      this.infoBanner.set('Your session expired. Please sign in again.');
    }
  }

  protected onSubmit(): void {
    if (this.form.invalid || this.isSubmitting()) {
      this.form.markAllAsTouched();
      return;
    }

    this.isSubmitting.set(true);
    this.errorMessage.set(null);
    this.infoBanner.set(null);

    const payload = this.form.getRawValue();
    this.authService
      .login({
        organizationCode: payload.organizationCode.trim(),
        emailOrUsername: payload.emailOrUsername.trim(),
        password: payload.password
      })
      .subscribe({
        next: () => {
          this.isSubmitting.set(false);
          if (this.authService.isPlatformAdmin()) {
            void this.router.navigateByUrl('/platform/organizations');
            return;
          }
          const rawReturn = this.route.snapshot.queryParamMap.get('returnUrl') || '';
          const returnUrl = rawReturn.startsWith('/') && !rawReturn.startsWith('//') ? rawReturn : '/dashboard';
          void this.router.navigateByUrl(returnUrl);
        },
        error: (err: HttpErrorResponse) => {
          this.isSubmitting.set(false);
          if (err.status === 0) {
            this.errorMessage.set('Unable to reach backend API. Verify the server is running.');
          } else if (err.status === 503) {
            this.errorMessage.set(
              err.error?.message || 'PostgreSQL database is currently unavailable.'
            );
          } else {
            this.errorMessage.set(
              err.error?.message || 'Sign in failed. Please verify your credentials.'
            );
          }
        }
      });
  }
}
