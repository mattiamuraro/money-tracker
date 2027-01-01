import { inject } from '@angular/core';
import { Router, Routes } from '@angular/router';
import { authGuard } from './auth/auth.guard';

export const routes: Routes = [
  {
    path: 'login',
    loadComponent: () =>
      import('./features/auth/login-page.component').then((m) => m.LoginPageComponent),
  },
  {
    path: '',
    loadComponent: () =>
      import('./features/home/home-page.component').then((m) => m.HomePageComponent),
    canActivate: [authGuard],
  },
  {
    path: 'transactions',
    loadComponent: () =>
      import('./features/payments/payments-page.component').then((m) => m.PaymentsPageComponent),
    canActivate: [authGuard],
  },
  {
    path: 'forecasts',
    loadComponent: () =>
      import('./features/forecasts/forecasts-page.component').then((m) => m.ForecastsPageComponent),
    canActivate: [authGuard],
  },
  {
    path: 'net-worth',
    loadComponent: () =>
      import('./features/accounts/accounts-page.component').then((m) => m.AccountsPageComponent),
    canActivate: [authGuard],
  },
  {
    path: 'receivables',
    loadComponent: () =>
      import('./features/receivables/receivables-page.component').then(
        (m) => m.ReceivablesPageComponent,
      ),
    canActivate: [authGuard],
  },
  {
    path: 'investments',
    loadComponent: () =>
      import('./features/investments/investments-page.component').then(
        (m) => m.InvestmentsPageComponent,
      ),
    canActivate: [authGuard],
  },
  {
    path: 'categories',
    loadComponent: () =>
      import('./features/categories/admin-categories-page.component').then(
        (m) => m.AdminCategoriesPageComponent,
      ),
    canActivate: [authGuard],
  },
  // Old URLs, kept so bookmarks keep working.
  {
    path: 'import',
    redirectTo: () =>
      inject(Router).createUrlTree(['/transactions'], { queryParams: { tab: 'import' } }),
  },
  { path: 'payments', redirectTo: 'transactions' },
  { path: 'admin/categories', redirectTo: 'categories' },
  { path: '**', redirectTo: '' },
];
