import React, { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { apiClient, subscribeForbidden } from '@/api/client';
import type { components } from '@/api/schema';

export type UserAuthInfo = components['schemas']['UserAuthInfoDto'];
export type RbacModule = components['schemas']['RbacModule'];
export type RbacAction = components['schemas']['RbacAction'];

interface AuthContextValue {
  user: UserAuthInfo | null;
  isLoading: boolean;
  isAuthenticated: boolean;
  hasPermission: (module: RbacModule, action: RbacAction) => boolean;
  hasAnyRole: (...roles: string[]) => boolean;
  selectedFy: string;
  setSelectedFy: (fy: string) => void;
  forbiddenBanner: string | null;
  dismissForbiddenBanner: () => void;
  logout: () => Promise<void>;
  refreshAuth: () => Promise<void>;
}

const AuthContext = createContext<AuthContextValue | null>(null);

export const AuthProvider: React.FC<{ children: React.ReactNode }> = ({ children }) => {
  const queryClient = useQueryClient();
  const [selectedFy, setSelectedFy] = useState<string>('2026-27');
  const [forbiddenBanner, setForbiddenBanner] = useState<string | null>(null);

  useEffect(() => {
    return subscribeForbidden((msg) => setForbiddenBanner(msg));
  }, []);

  const { data: user, isLoading, refetch } = useQuery({
    queryKey: ['auth', 'me'],
    queryFn: async () => {
      try {
        const { data, error, response } = await apiClient.GET('/api/v1/auth/me');
        if (response?.status === 401 || error || !data) return null;
        return data;
      } catch {
        return null;
      }
    },
    retry: false,
    staleTime: 60_000,
  });

  const permissionSet = useMemo(() => {
    const set = new Set<string>();
    if (user?.permissions) {
      for (const p of user.permissions) {
        set.add(`${p.module}:${p.action}`);
      }
    }
    return set;
  }, [user]);

  const hasPermission = useCallback(
    (module: RbacModule, action: RbacAction) => {
      if (!user) return false;
      if (user.roles?.includes('SuperAdmin')) return true;
      return permissionSet.has(`${module}:${action}`);
    },
    [user, permissionSet],
  );

  const hasAnyRole = useCallback(
    (...roles: string[]) => {
      if (!user?.roles) return false;
      return roles.some((r) => user.roles.includes(r));
    },
    [user],
  );

  const logout = useCallback(async () => {
    await apiClient.POST('/api/v1/auth/logout');
    setForbiddenBanner(null);
    queryClient.setQueryData(['auth', 'me'], null);
    queryClient.clear();
  }, [queryClient]);

  const refreshAuth = useCallback(async () => {
    await refetch();
  }, [refetch]);

  return (
    <AuthContext.Provider
      value={{
        user: user ?? null,
        isLoading,
        isAuthenticated: Boolean(user),
        hasPermission,
        hasAnyRole,
        selectedFy,
        setSelectedFy,
        forbiddenBanner,
        dismissForbiddenBanner: () => setForbiddenBanner(null),
        logout,
        refreshAuth,
      }}
    >
      {children}
    </AuthContext.Provider>
  );
};

export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth must be used inside AuthProvider');
  return ctx;
}
