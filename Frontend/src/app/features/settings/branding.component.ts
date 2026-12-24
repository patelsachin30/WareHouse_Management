import { CommonModule } from '@angular/common';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../../core/models/api-response.model';
import { AuthService } from '../../core/services/auth.service';

interface OrganizationBranding {
  organizationId: number;
  organizationCode: string;
  organizationName: string;
  logoDataUrl?: string | null;
  signatureDataUrl?: string | null;
  receiptFooterNote?: string | null;
}

const MAX_BYTES = 512 * 1024;

@Component({
  selector: 'app-branding',
  standalone: true,
  imports: [
    CommonModule, FormsModule,
    MatCardModule, MatButtonModule, MatIconModule,
    MatFormFieldModule, MatInputModule, MatProgressBarModule
  ],
  templateUrl: './branding.component.html',
  styleUrls: ['../../shared/styles/_master-page.scss', './branding.component.scss']
})
export class BrandingComponent implements OnInit {
  private readonly http = inject(HttpClient);
  protected readonly authService = inject(AuthService);
  private readonly url = `${environment.apiBaseUrl}/organization/branding`;

  protected readonly isLoading = signal(true);
  protected readonly isSaving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly successMessage = signal<string | null>(null);
  protected readonly orgName = signal('');
  protected readonly orgCode = signal('');
  protected readonly logoDataUrl = signal<string | null>(null);
  protected readonly signatureDataUrl = signal<string | null>(null);
  protected footerNote = '';

  protected readonly canEdit = () => this.authService.hasPermission('MASTERS', 'canEdit');

  ngOnInit(): void {
    this.http.get<ApiResponse<OrganizationBranding>>(this.url).subscribe({
      next: (res) => {
        this.isLoading.set(false);
        const d = res.data;
        if (d) {
          this.orgName.set(d.organizationName);
          this.orgCode.set(d.organizationCode);
          this.logoDataUrl.set(d.logoDataUrl || null);
          this.signatureDataUrl.set(d.signatureDataUrl || null);
          this.footerNote = d.receiptFooterNote || '';
        }
      },
      error: (err: HttpErrorResponse) => {
        this.isLoading.set(false);
        this.errorMessage.set(err.error?.message || 'Unable to load organization branding.');
      }
    });
  }

  protected onFileSelected(event: Event, kind: 'logo' | 'signature'): void {
    this.errorMessage.set(null);
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    if (!file) return;

    if (!['image/png', 'image/jpeg', 'image/jpg'].includes(file.type)) {
      this.errorMessage.set('Only PNG or JPEG images are allowed (SVG is blocked for security).');
      input.value = '';
      return;
    }
    if (file.size > MAX_BYTES) {
      this.errorMessage.set('Image size must be 512 KB or smaller.');
      input.value = '';
      return;
    }

    const reader = new FileReader();
    reader.onload = () => {
      const result = typeof reader.result === 'string' ? reader.result : null;
      if (kind === 'logo') this.logoDataUrl.set(result);
      else this.signatureDataUrl.set(result);
    };
    reader.readAsDataURL(file);
    input.value = '';
  }

  protected save(): void {
    if (this.isSaving() || !this.canEdit()) return;
    this.isSaving.set(true);
    this.errorMessage.set(null);
    this.successMessage.set(null);

    this.http.put<ApiResponse<OrganizationBranding>>(this.url, {
      logoDataUrl: this.logoDataUrl(),
      signatureDataUrl: this.signatureDataUrl(),
      receiptFooterNote: this.footerNote.trim() || null
    }).subscribe({
      next: () => {
        this.isSaving.set(false);
        this.successMessage.set('Organization branding saved! All new PDF receipts, gate passes, and payment slips will use this logo and signature.');
      },
      error: (err: HttpErrorResponse) => {
        this.isSaving.set(false);
        this.errorMessage.set(err.error?.message || 'Unable to save branding.');
      }
    });
  }
}
