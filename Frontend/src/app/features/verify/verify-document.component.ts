import { CommonModule, DatePipe, DecimalPipe } from '@angular/common';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { MatCardModule } from '@angular/material/card';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { ActivatedRoute } from '@angular/router';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../../core/models/api-response.model';

interface VerifyReceipt {
  receiptNo: string;
  receiptDate: string;
  receiptType: string;
  status: string;
  organizationName: string;
  warehouseName: string;
  traderName: string;
  grainSummary?: string | null;
  totalBags: number;
  totalQuantity: number;
  unitCode: string;
  isCancelled: boolean;
  cancellationReason?: string | null;
  verifiedAtUtc: string;
}

interface VerifyGatePass {
  gatePassNo: string;
  outwardNo: string;
  status: string;
  organizationName: string;
  warehouseName: string;
  vehicleNo: string;
  totalBags: number;
  totalWeight: number;
  unitCode: string;
  issuedOn: string;
  isCancelled: boolean;
  verifiedAtUtc: string;
}

@Component({
  selector: 'app-verify-document',
  standalone: true,
  imports: [CommonModule, DatePipe, DecimalPipe, MatCardModule, MatIconModule, MatProgressSpinnerModule],
  templateUrl: './verify-document.component.html',
  styleUrl: './verify-document.component.scss'
})
export class VerifyDocumentComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly http = inject(HttpClient);

  protected readonly docType = signal<'receipt' | 'gatepass'>('receipt');
  protected readonly isLoading = signal(true);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly receipt = signal<VerifyReceipt | null>(null);
  protected readonly gatePass = signal<VerifyGatePass | null>(null);

  ngOnInit(): void {
    const type = (this.route.snapshot.data['docType'] as 'receipt' | 'gatepass') || 'receipt';
    const token = this.route.snapshot.paramMap.get('token') || '';
    this.docType.set(type);

    const endpoint = `${environment.apiBaseUrl}/verify/${type}/${token}`;
    if (type === 'receipt') {
      this.http.get<ApiResponse<VerifyReceipt>>(endpoint).subscribe({
        next: (res) => { this.isLoading.set(false); this.receipt.set(res.data || null); },
        error: (err: HttpErrorResponse) => {
          this.isLoading.set(false);
          this.errorMessage.set(err.error?.message || 'Verification failed. This QR code is invalid or expired.');
        }
      });
    } else {
      this.http.get<ApiResponse<VerifyGatePass>>(endpoint).subscribe({
        next: (res) => { this.isLoading.set(false); this.gatePass.set(res.data || null); },
        error: (err: HttpErrorResponse) => {
          this.isLoading.set(false);
          this.errorMessage.set(err.error?.message || 'Verification failed. This QR code is invalid or expired.');
        }
      });
    }
  }
}
