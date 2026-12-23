import { BreakpointObserver, Breakpoints } from '@angular/cdk/layout';
import { CommonModule } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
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
  protected readonly authService = inject(AuthService);

  protected readonly isMobile = signal(false);
  protected readonly sidenavOpen = signal(true);

  protected readonly primaryNav: NavItem[] = [
    { label: 'Dashboard', icon: 'dashboard', route: '/dashboard' },
    { label: 'Trader Master', icon: 'groups', route: '/masters/traders' },
    { label: 'Grain Master', icon: 'grain', route: '/masters/grains' },
    { label: 'Warehouse Master', icon: 'warehouse', route: '/masters/warehouses' },
    { label: 'Godown Master', icon: 'domain', route: '/masters/godowns' },
    { label: 'Stack Master', icon: 'view_quilt', route: '/masters/stacks' },
    { label: 'Unit Master', icon: 'straighten', route: '/masters/units' },
    { label: 'Inward & Weighment', icon: 'scale', route: '/inward' },
    { label: 'Quality Inspection', icon: 'science', route: '/quality' },
    { label: 'Lots & Allocation', icon: 'inventory_2', route: '/lots' },
    { label: 'Warehouse Receipts', icon: 'receipt_long', route: '/receipts' },
    { label: 'Outward & Gate Pass', icon: 'local_shipping', route: '/outward' },
    { label: 'Stock & Ledger', icon: 'menu_book', route: '/stock' },
    { label: 'Billing & Payments', icon: 'payments', route: '/billing' },
    { label: 'Reports Center', icon: 'assessment', route: '/reports' },
    { label: 'User Master', icon: 'group', route: '/users' },
    { label: 'Roles & Permissions', icon: 'admin_panel_settings', route: '/roles' }
  ];

  protected readonly upcomingNav: NavItem[] = [];

  ngOnInit(): void {
    this.breakpointObserver.observe([Breakpoints.Handset, Breakpoints.TabletPortrait]).subscribe((state) => {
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
