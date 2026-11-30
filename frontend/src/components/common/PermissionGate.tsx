import React from 'react';
import { ShieldAlert } from 'lucide-react';
import { useAuth, type RbacAction, type RbacModule } from '@/contexts/AuthContext';

interface PermissionGateProps {
  module: RbacModule;
  action: RbacAction;
  children: React.ReactNode;
  fallback?: React.ReactNode;
  showForbiddenScreen?: boolean;
}

export const PermissionGate: React.FC<PermissionGateProps> = ({
  module,
  action,
  children,
  fallback = null,
  showForbiddenScreen = false,
}) => {
  const { hasPermission, isLoading } = useAuth();

  if (isLoading) return null;

  if (!hasPermission(module, action)) {
    if (showForbiddenScreen) {
      return (
        <div className="flex flex-col items-center justify-center rounded-lg border border-rose-200 bg-rose-50/60 p-10 text-center">
          <ShieldAlert className="h-10 w-10 text-rose-600 mb-3" />
          <h2 className="text-lg font-semibold text-slate-900">Access Restricted (403)</h2>
          <p className="mt-1 max-w-md text-sm text-slate-600">
            You lack the required <span className="font-mono font-medium">{module}.{action}</span> permission to view this section.
          </p>
        </div>
      );
    }
    return <>{fallback}</>;
  }

  return <>{children}</>;
};
