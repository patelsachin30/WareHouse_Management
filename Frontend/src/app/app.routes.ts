import { Routes } from '@angular/router';
import { authGuard, guestGuard } from './core/guards/auth.guard';
import { permissionGuard, platformAdminGuard, tenantOnlyGuard } from './core/guards/permission.guard';

export const routes: Routes = [
  {
    path: 'login',
    canActivate: [guestGuard],
    loadComponent: () =>
      import('./features/auth/login/login.component').then((m) => m.LoginComponent)
  },
  {
    path: 'forgot-password',
    canActivate: [guestGuard],
    loadComponent: () =>
      import('./features/auth/forgot-password/forgot-password.component').then(
        (m) => m.ForgotPasswordComponent
      )
  },
  {
    path: 'verify/receipt/:token',
    data: { docType: 'receipt' },
    loadComponent: () =>
      import('./features/verify/verify-document.component').then(
        (m) => m.VerifyDocumentComponent
      )
  },
  {
    path: 'verify/gatepass/:token',
    data: { docType: 'gatepass' },
    loadComponent: () =>
      import('./features/verify/verify-document.component').then(
        (m) => m.VerifyDocumentComponent
      )
  },
  {
    path: '',
    canActivate: [authGuard],
    loadComponent: () =>
      import('./layout/main-layout/main-layout.component').then((m) => m.MainLayoutComponent),
    children: [
      { path: '', redirectTo: 'dashboard', pathMatch: 'full' },
      {
        path: 'platform/organizations',
        canActivate: [platformAdminGuard()],
        loadComponent: () =>
          import('./features/platform/platform-organizations.component').then(
            (m) => m.PlatformOrganizationsComponent
          )
      },
      {
        path: 'dashboard',
        canActivate: [tenantOnlyGuard()],
        loadComponent: () =>
          import('./features/dashboard/dashboard.component').then((m) => m.DashboardComponent)
      },
      {
        path: 'masters/traders',
        canActivate: [permissionGuard('MASTERS', 'canView')],
        loadComponent: () =>
          import('./features/masters/traders/traders.component').then((m) => m.TradersComponent)
      },
      {
        path: 'masters/grains',
        canActivate: [permissionGuard('MASTERS', 'canView')],
        loadComponent: () =>
          import('./features/masters/grains/grains.component').then((m) => m.GrainsComponent)
      },
      {
        path: 'masters/warehouses',
        canActivate: [permissionGuard('MASTERS', 'canView')],
        loadComponent: () =>
          import('./features/masters/warehouses/warehouses.component').then((m) => m.WarehousesComponent)
      },
      {
        path: 'masters/godowns',
        canActivate: [permissionGuard('MASTERS', 'canView')],
        loadComponent: () =>
          import('./features/masters/godowns/godowns.component').then((m) => m.GodownsComponent)
      },
      {
        path: 'masters/stacks',
        canActivate: [permissionGuard('MASTERS', 'canView')],
        loadComponent: () =>
          import('./features/masters/stacks/stacks.component').then((m) => m.StacksComponent)
      },
      {
        path: 'masters/units',
        canActivate: [permissionGuard('MASTERS', 'canView')],
        loadComponent: () =>
          import('./features/masters/units/units.component').then((m) => m.UnitsComponent)
      },
      {
        path: 'settings/branding',
        canActivate: [permissionGuard('MASTERS', 'canView')],
        loadComponent: () =>
          import('./features/settings/branding.component').then((m) => m.BrandingComponent)
      },
      {
        path: 'inward',
        canActivate: [permissionGuard('INWARD', 'canView')],
        loadComponent: () =>
          import('./features/inward/inward.component').then((m) => m.InwardComponent)
      },
      {
        path: 'quality',
        canActivate: [permissionGuard('QUALITY', 'canView')],
        loadComponent: () =>
          import('./features/quality/quality.component').then((m) => m.QualityComponent)
      },
      {
        path: 'lots',
        canActivate: [permissionGuard('LOTS', 'canView')],
        loadComponent: () =>
          import('./features/lots/lots.component').then((m) => m.LotsComponent)
      },
      {
        path: 'receipts',
        canActivate: [permissionGuard('RECEIPTS', 'canView')],
        loadComponent: () =>
          import('./features/receipts/receipts.component').then((m) => m.ReceiptsComponent)
      },
      {
        path: 'stock',
        canActivate: [permissionGuard('STOCK', 'canView')],
        loadComponent: () =>
          import('./features/stock/stock-ledger.component').then((m) => m.StockLedgerComponent)
      },
      {
        path: 'outward',
        canActivate: [permissionGuard('OUTWARD', 'canView')],
        loadComponent: () =>
          import('./features/outward/outward.component').then((m) => m.OutwardComponent)
      },
      {
        path: 'billing',
        canActivate: [permissionGuard('BILLING', 'canView')],
        loadComponent: () =>
          import('./features/billing/billing.component').then((m) => m.BillingComponent)
      },
      {
        path: 'reports',
        canActivate: [permissionGuard('REPORTS', 'canView')],
        loadComponent: () =>
          import('./features/reports/reports.component').then((m) => m.ReportsComponent)
      },
      {
        path: 'users',
        canActivate: [permissionGuard('USERS', 'canView')],
        loadComponent: () =>
          import('./features/users/users.component').then((m) => m.UsersComponent)
      },
      {
        path: 'roles',
        canActivate: [permissionGuard('ROLES', 'canView')],
        loadComponent: () =>
          import('./features/roles/roles.component').then((m) => m.RolesComponent)
      }
    ]
  },
  {
    path: '**',
    redirectTo: 'dashboard'
  }
];
