import { Routes } from '@angular/router';
import { authGuard, guestGuard } from './core/guards/auth.guard';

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
    path: '',
    canActivate: [authGuard],
    loadComponent: () =>
      import('./layout/main-layout/main-layout.component').then((m) => m.MainLayoutComponent),
    children: [
      { path: '', redirectTo: 'dashboard', pathMatch: 'full' },
      {
        path: 'dashboard',
        loadComponent: () =>
          import('./features/dashboard/dashboard.component').then((m) => m.DashboardComponent)
      },
      {
        path: 'masters/traders',
        loadComponent: () =>
          import('./features/masters/traders/traders.component').then((m) => m.TradersComponent)
      },
      {
        path: 'masters/grains',
        loadComponent: () =>
          import('./features/masters/grains/grains.component').then((m) => m.GrainsComponent)
      },
      {
        path: 'masters/warehouses',
        loadComponent: () =>
          import('./features/masters/warehouses/warehouses.component').then((m) => m.WarehousesComponent)
      },
      {
        path: 'masters/godowns',
        loadComponent: () =>
          import('./features/masters/godowns/godowns.component').then((m) => m.GodownsComponent)
      },
      {
        path: 'masters/stacks',
        loadComponent: () =>
          import('./features/masters/stacks/stacks.component').then((m) => m.StacksComponent)
      },
      {
        path: 'masters/units',
        loadComponent: () =>
          import('./features/masters/units/units.component').then((m) => m.UnitsComponent)
      },
      {
        path: 'inward',
        loadComponent: () =>
          import('./features/inward/inward.component').then((m) => m.InwardComponent)
      },
      {
        path: 'quality',
        loadComponent: () =>
          import('./features/quality/quality.component').then((m) => m.QualityComponent)
      },
      {
        path: 'lots',
        loadComponent: () =>
          import('./features/lots/lots.component').then((m) => m.LotsComponent)
      },
      {
        path: 'receipts',
        loadComponent: () =>
          import('./features/receipts/receipts.component').then((m) => m.ReceiptsComponent)
      },
      {
        path: 'stock',
        loadComponent: () =>
          import('./features/stock/stock-ledger.component').then((m) => m.StockLedgerComponent)
      },
      {
        path: 'outward',
        loadComponent: () =>
          import('./features/outward/outward.component').then((m) => m.OutwardComponent)
      },
      {
        path: 'billing',
        loadComponent: () =>
          import('./features/billing/billing.component').then((m) => m.BillingComponent)
      },
      {
        path: 'reports',
        loadComponent: () =>
          import('./features/reports/reports.component').then((m) => m.ReportsComponent)
      },
      {
        path: 'users',
        loadComponent: () =>
          import('./features/users/users.component').then((m) => m.UsersComponent)
      },
      {
        path: 'roles',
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
