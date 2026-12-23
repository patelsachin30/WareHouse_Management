import { CommonModule } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatChipsModule } from '@angular/material/chips';
import { MatDividerModule } from '@angular/material/divider';
import { MatIconModule } from '@angular/material/icon';
import { MatToolbarModule } from '@angular/material/toolbar';
import { DatabaseHealth, HealthStatus } from '../../core/models/api-response.model';
import { HealthService } from '../../core/services/health.service';

interface PlannedModule {
  icon: string;
  title: string;
  description: string;
  phase: string;
}

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [
    CommonModule,
    MatToolbarModule,
    MatCardModule,
    MatButtonModule,
    MatIconModule,
    MatChipsModule,
    MatDividerModule
  ],
  templateUrl: './dashboard.component.html',
  styleUrl: './dashboard.component.scss'
})
export class DashboardComponent implements OnInit {
  private readonly healthService = inject(HealthService);

  protected readonly apiHealth = signal<HealthStatus | null>(null);
  protected readonly apiError = signal<string | null>(null);
  protected readonly dbHealth = signal<DatabaseHealth | null>(null);
  protected readonly dbError = signal<string | null>(null);
  protected readonly isChecking = signal(false);

  protected readonly commodities = ['Wheat', 'Chana', 'Soybean', 'Paddy', 'Maize', 'Mustard'];

  protected readonly plannedModules: PlannedModule[] = [
    {
      icon: 'domain',
      title: 'Tenants & Auth',
      description: 'Multi-tenant organizations, JWT authentication, role-based access, hashed passwords.',
      phase: 'Phase 2'
    },
    {
      icon: 'inventory_2',
      title: 'Masters & Godowns',
      description: 'Traders, commodities, quality specs, godowns, chambers, and stack locations.',
      phase: 'Phase 3'
    },
    {
      icon: 'scale',
      title: 'Inward & Weighment',
      description: 'Gate entry, gross/tare/net weighment (NUMERIC precision), and quality inspection.',
      phase: 'Phase 4'
    },
    {
      icon: 'receipt_long',
      title: 'Lots & Receipts',
      description: 'Lot creation, stack allocation, and QuestPDF warehouse receipt generation.',
      phase: 'Phase 5'
    },
    {
      icon: 'local_shipping',
      title: 'Partial & Full Release',
      description: 'Transactional stock deductions, gate passes, billing, and full audit trails.',
      phase: 'Phase 6'
    }
  ];

  ngOnInit(): void {
    this.checkSystemHealth();
  }

  protected checkSystemHealth(): void {
    this.isChecking.set(true);
    this.apiError.set(null);
    this.dbError.set(null);

    this.healthService.getApiHealth().subscribe({
      next: (res) => {
        this.apiHealth.set(res.data);
        this.isChecking.set(false);
      },
      error: () => {
        this.apiHealth.set(null);
        this.apiError.set('Unable to reach backend API on http://localhost:5050.');
        this.isChecking.set(false);
      }
    });

    this.healthService.getDatabaseHealth().subscribe({
      next: (res) => {
        this.dbHealth.set(res.data);
      },
      error: (err) => {
        this.dbHealth.set(null);
        const serverMsg = err?.error?.message;
        this.dbError.set(serverMsg || 'PostgreSQL connection unavailable.');
      }
    });
  }
}
