import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService, PermissionActionKey } from '../services/auth.service';

export function permissionGuard(
  moduleCode: string,
  action: PermissionActionKey = 'canView'
): CanActivateFn {
  return () => {
    const authService = inject(AuthService);
    const router = inject(Router);
    if (!authService.isAuthenticated()) {
      return router.createUrlTree(['/login']);
    }
    if (authService.hasPermission(moduleCode, action)) {
      return true;
    }
    return router.createUrlTree(['/dashboard']);
  };
}
