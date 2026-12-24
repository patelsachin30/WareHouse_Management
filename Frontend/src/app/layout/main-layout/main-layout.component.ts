import { BreakpointObserver, Breakpoints } from '@angular/cdk/layout';
import { CommonModule } from '@angular/common';
import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatDividerModule } from '@angular/material/divider';
import { MatIconModule } from '@angular/material/icon';
import { MatListModule } from '@angular/material/list';
import { MatMenuModule } from '@angular/material/menu';
import { MatSidenavModule } from '@angular/material/sidenav';
import { MatToolbarModule } from '@angular/material/toolbar';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';

interface NavItem {
  label: string;
  icon: string;
  route: string;
  moduleCode?: string;
  badge?: string;
  disabled?: boolean;
}

@Component({
  selector: 'app-main-layout',
  standalone: true,
  imports: [
    CommonModule,
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    MatSidenavModule,
    MatToolbarModule,
    MatListModule,
    MatIconModule,
    MatButtonModule,
    MatMenuModule,
    MatDividerModule
  ],
  templateUrl: './main-layout.component.html',
  styleUrl: './main-layout.component.scss'
})
export class MainLayoutComponent implements OnInit {
  private readonly breakpointObserver = inject(BreakpointObserver);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly authService = inject(AuthService);

  protected readonly isMobile = signal(false);
  protected readonly sidenavOpen = signal(true);

  protected readonly primaryNav: NavItem[] = [
    { label: 'Dashboard', icon: 'dashboard', route: '/dashboard' },
    { label: 'Trader Master', icon: 'groups', route: '/masters/traders', moduleCode: 'MASTERS' },
    { label: 'Grain Master', icon: 'grain', route: '/masters/grains', moduleCode: 'MASTERS' },
    { label: 'Warehouse Master', icon: 'warehouse', route: '/masters/warehouses', moduleCode: 'MASTERS' },
    { label: 'Godown Master', icon: 'domain', route: '/masters/godowns', moduleCode: 'MASTERS' },
    { label: 'Stack Master', icon: 'view_quilt', route: '/masters/stacks', moduleCode: 'MASTERS' },
    { label: 'Unit Master', icon: 'straighten', route: '/masters/units', moduleCode: 'MASTERS' },
    { label: 'Organization Branding', icon: 'palette', route: '/settings/branding', moduleCode: 'MASTERS' },
    { label: 'Inward & Weighment', icon: 'scale', route: '/inward', moduleCode: 'INWARD' },
    { label: 'Quality Inspection', icon: 'science', route: '/quality', moduleCode: 'QUALITY' },
    { label: 'Lots & Allocation', icon: 'inventory_2', route: '/lots', moduleCode: 'LOTS' },
    { label: 'Warehouse Receipts', icon: 'receipt_long', route: '/receipts', moduleCode: 'RECEIPTS' },
    { label: 'Outward & Gate Pass', icon: 'local_shipping', route: '/outward', moduleCode: 'OUTWARD' },
    { label: 'Stock & Ledger', icon: 'menu_book', route: '/stock', moduleCode: 'STOCK' },
    { label: 'Billing & Payments', icon: 'payments', route: '/billing', moduleCode: 'BILLING' },
    { label: 'Reports Center', icon: 'assessment', route: '/reports', moduleCode: 'REPORTS' },
    { label: 'User Master', icon: 'group', route: '/users', moduleCode: 'USERS' },
    { label: 'Roles & Permissions', icon: 'admin_panel_settings', route: '/roles', moduleCode: 'ROLES' }
  ];

  // Strictly show only menu items the logged-in user has canView permission for
  protected readonly visibleNav = computed(() => {
    const user = this.authService.currentUser();
    if (!user) {
      return [];
    }
    if (this.authService.isPlatformAdmin()) {
      return [
        { label: 'Organizations (SaaS)', icon: 'corporate_fare', route: '/platform/organizations' }
      ];
    }
    return this.primaryNav.filter((item) => {
      if (!item.moduleCode) {
        return true; // Dashboard always remains accessible as landing page
      }
      return this.authService.hasPermission(item.moduleCode, 'canView');
    });
  });

  protected readonly canViewUsers = computed(() => this.authService.hasPermission('USERS', 'canView'));
  protected readonly canViewRoles = computed(() => this.authService.hasPermission('ROLES', 'canView'));

  ngOnInit(): void {
    // Always sync latest permissions from DB so admin changes reflect immediately
    this.authService.refreshProfile().subscribe({ error: () => undefined });

    this.breakpointObserver
      .observe([Breakpoints.Handset, Breakpoints.TabletPortrait])
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((state) => {
        const mobile = state.matches;
        this.isMobile.set(mobile);
        this.sidenavOpen.set(!mobile);
      });
  }

  protected toggleSidenav(): void {
    this.sidenavOpen.update((v) => !v);
  }

  protected closeOnMobile(): void {
    if (this.isMobile()) {
      this.sidenavOpen.set(false);
    }
  }

  protected logout(): void {
    this.authService.logout(true);
  }

  protected userInitials(): string {
    const name = this.authService.currentUser()?.fullName?.trim();
    if (!name) {
      return 'U';
    }
    const parts = name.split(/\s+/);
    return (parts[0][0] + (parts.length > 1 ? parts[parts.length - 1][0] : '')).toUpperCase();
  }
}
