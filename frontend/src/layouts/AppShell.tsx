import React, { useEffect, useRef, useState } from 'react';
import { Link, Outlet, useLocation, useNavigate } from 'react-router-dom';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Activity, BarChart3, Bell, Building2, CalendarCheck2, CalendarDays, CheckSquare,
  ChevronDown, ClipboardList, Clock, FileSpreadsheet, FolderLock, IndianRupee,
  KeyRound, LayoutDashboard, LogOut, Menu, Receipt, Search, ShieldCheck, Users,
  UserCog, X,
} from 'lucide-react';
import { useAuth, type RbacModule } from '@/contexts/AuthContext';
import { formatFinancialYear } from '@/lib/format';
import { cn } from '@/lib/utils';

interface NavItem {
  label: string;
  to: string;
  icon: React.FC<{ className?: string }>;
  module: RbacModule;
  action?: 'View' | 'Create';
}

const PRIMARY_NAV: NavItem[] = [
  { label: 'Desk', to: '/', icon: LayoutDashboard, module: 'Dashboard' },
  { label: 'My Work', to: '/dashboard/employee', icon: ClipboardList, module: 'Tasks' },
  { label: 'Tasks', to: '/tasks', icon: CheckSquare, module: 'Tasks' },
  { label: 'Clients', to: '/clients', icon: Building2, module: 'Clients' },
];

const PRACTICE_NAV: NavItem[] = [
  { label: 'Statutory Compliance', to: '/compliance', icon: CalendarCheck2, module: 'Compliance' },
  { label: 'Document Vault', to: '/documents', icon: FolderLock, module: 'Documents' },
  { label: 'Review Queue', to: '/reviews', icon: ShieldCheck, module: 'Tasks' },
  { label: 'Timesheets', to: '/timesheets', icon: Clock, module: 'Timesheets' },
  { label: 'Workload & Capacity', to: '/workload', icon: Activity, module: 'Reports' },
  { label: 'Employees Directory', to: '/employees', icon: Users, module: 'Employees' },
];

const FINANCE_NAV: NavItem[] = [
  { label: 'GST Invoices & Notes', to: '/billing/invoices', icon: Receipt, module: 'Invoices' },
  { label: 'Receipts & Allocations', to: '/billing/receipts', icon: IndianRupee, module: 'Receipts' },
  { label: 'Receivables Ageing', to: '/billing/ageing', icon: BarChart3, module: 'Invoices' },
  { label: 'Fee Arrangements', to: '/billing/fees', icon: CalendarDays, module: 'Invoices' },
  { label: 'Finance Dashboard', to: '/dashboard/finance', icon: IndianRupee, module: 'Reports' },
  { label: 'Partner 16-KPI MIS', to: '/dashboard/partner', icon: BarChart3, module: 'Reports' },
  { label: 'Manager Control View', to: '/dashboard/manager', icon: LayoutDashboard, module: 'Dashboard' },
];

const ADMIN_NAV: NavItem[] = [
  { label: 'Import Clients', to: '/clients/import', icon: FileSpreadsheet, module: 'Clients', action: 'Create' },
  { label: 'Users & Scopes', to: '/admin/users', icon: UserCog, module: 'Users' },
  { label: 'Permission Matrix', to: '/admin/roles', icon: ShieldCheck, module: 'Roles' },
  { label: 'Master Data', to: '/admin/masters', icon: CalendarDays, module: 'Departments' },
  { label: 'Audit Logs', to: '/admin/audit-logs', icon: KeyRound, module: 'AuditLogs' },
];

interface NotificationDto {
  id: string;
  title: string;
  message: string;
  actionUrl?: string | null;
  isRead: boolean;
  createdAt: string;
}

interface SearchHit {
  category: string;
  id: string;
  title: string;
  subtitle: string;
  route: string;
}

export const AppShell: React.FC = () => {
  const {
    user,
    hasPermission,
    hasAnyRole,
    selectedFy,
    setSelectedFy,
    forbiddenBanner,
    dismissForbiddenBanner,
    logout,
  } = useAuth();
  const location = useLocation();
  const navigate = useNavigate();
  const qc = useQueryClient();

  const [mobileOpen, setMobileOpen] = useState(false);
  const [openMenu, setOpenMenu] = useState<'practice' | 'finance' | 'admin' | 'notifications' | null>(null);
  const [searchOpen, setSearchOpen] = useState(false);
  const [searchTerm, setSearchTerm] = useState('');
  const navAreaRef = useRef<HTMLDivElement>(null);
  const notifRef = useRef<HTMLDivElement>(null);

  const isPrincipalOrManager = hasAnyRole('Partner', 'SuperAdmin', 'Manager');

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') {
        e.preventDefault();
        setSearchOpen((v) => !v);
      } else if (e.key === 'Escape') {
        setOpenMenu(null);
        setSearchOpen(false);
      }
    };
    const onMouseDown = (e: MouseEvent) => {
      const target = e.target as Node;
      if (navAreaRef.current && !navAreaRef.current.contains(target) && notifRef.current && !notifRef.current.contains(target)) {
        setOpenMenu(null);
      }
    };
    window.addEventListener('keydown', onKey);
    document.addEventListener('mousedown', onMouseDown);
    return () => {
      window.removeEventListener('keydown', onKey);
      document.removeEventListener('mousedown', onMouseDown);
    };
  }, []);

  const notificationsQuery = useQuery({
    queryKey: ['my-notifications'],
    enabled: !!user,
    queryFn: async () => {
      const res = await fetch('/api/v1/notifications', { credentials: 'include' });
      if (!res.ok) return [] as NotificationDto[];
      return (await res.json()) as NotificationDto[];
    },
  });

  const searchQuery = useQuery({
    queryKey: ['global-search', searchTerm],
    enabled: searchOpen && searchTerm.trim().length >= 2,
    queryFn: async () => {
      const res = await fetch(`/api/v1/search?q=${encodeURIComponent(searchTerm.trim())}`, { credentials: 'include' });
      if (!res.ok) return { items: [] as SearchHit[] };
      return (await res.json()) as { items: SearchHit[] };
    },
  });

  const visiblePrimary = PRIMARY_NAV.filter((item) => hasPermission(item.module, item.action ?? 'View')).map((item) =>
    item.to === '/' && !isPrincipalOrManager ? { ...item, label: 'My Desk' } : item,
  );
  const visiblePractice = PRACTICE_NAV.filter((item) => hasPermission(item.module, item.action ?? 'View'));
  const visibleFinance = FINANCE_NAV.filter((item) => hasPermission(item.module, item.action ?? 'View'));
  const visibleAdmin = ADMIN_NAV.filter((item) => hasPermission(item.module, item.action ?? 'View'));
  const allVisible = [...visiblePrimary, ...visiblePractice, ...visibleFinance, ...visibleAdmin];

  const unreadCount = (notificationsQuery.data ?? []).filter((n) => !n.isRead).length;

  const markRead = async (id: string, actionUrl?: string | null) => {
    await fetch(`/api/v1/notifications/${id}/read`, { method: 'POST', credentials: 'include' });
    qc.invalidateQueries({ queryKey: ['my-notifications'] });
    setOpenMenu(null);
    if (actionUrl) navigate(actionUrl);
  };

  const markAllRead = async () => {
    await fetch('/api/v1/notifications/read-all', { method: 'POST', credentials: 'include' });
    qc.invalidateQueries({ queryKey: ['my-notifications'] });
  };

  const handleLogout = async () => {
    await logout();
    navigate('/login');
  };

  const isActive = (to: string) =>
    to === '/' ? location.pathname === '/' : location.pathname === to || location.pathname.startsWith(`${to}/`);

  const renderDropdown = (id: 'practice' | 'finance' | 'admin', label: string, items: NavItem[]) => {
    if (items.length === 0) return null;
    const isOpen = openMenu === id;
    const activeChild = items.some((i) => isActive(i.to));
    return (
      <div className="relative shrink-0">
        <button
          type="button"
          aria-expanded={isOpen}
          onClick={() => setOpenMenu(isOpen ? null : id)}
          className={cn(
            'inline-flex items-center gap-1 rounded-md px-2.5 py-1.5 text-[13px] font-medium transition-colors cursor-pointer whitespace-nowrap',
            activeChild
              ? 'bg-[#ecfdf5] text-[#065f46] font-semibold'
              : 'text-[#57534e] hover:bg-[#faf8f5] hover:text-[#1c1917]',
          )}
        >
          <span>{label}</span>
          <ChevronDown className={cn('h-3.5 w-3.5 transition-transform', isOpen && 'rotate-180')} />
        </button>
        {isOpen && (
          <div className="absolute left-0 top-full mt-2 z-40 w-56 rounded-lg border border-[#e7e5e4] bg-white p-1.5 shadow-lg">
            {items.map((item) => {
              const Icon = item.icon;
              return (
                <Link
                  key={item.to}
                  to={item.to}
                  onClick={() => setOpenMenu(null)}
                  className={cn(
                    'flex items-center gap-2 rounded-md px-3 py-2 text-xs font-medium',
                    isActive(item.to)
                      ? 'bg-[#ecfdf5] text-[#065f46]'
                      : 'text-[#57534e] hover:bg-[#faf8f5] hover:text-[#1c1917]',
                  )}
                >
                  <Icon className="h-3.5 w-3.5 shrink-0" />
                  <span>{item.label}</span>
                </Link>
              );
            })}
          </div>
        )}
      </div>
    );
  };

  return (
    <div className="min-h-screen bg-[#faf8f5] text-[#1c1917] flex flex-col">
      {/* Top Horizontal Navigation Strip */}
      <header className="sticky top-0 z-30 border-b border-[#e7e5e4] bg-white/95 backdrop-blur-xs">
        <div className="mx-auto flex h-16 max-w-[1440px] items-center justify-between gap-3 px-4 lg:px-6">
          {/* Left: Brand + Horizontal Links */}
          <div ref={navAreaRef} className="flex items-center gap-3 min-w-0">
            <button
              onClick={() => setMobileOpen((o) => !o)}
              className="lg:hidden rounded-md p-1.5 text-[#57534e] hover:bg-[#faf8f5]"
              aria-label="Toggle navigation"
            >
              {mobileOpen ? <X className="h-5 w-5" /> : <Menu className="h-5 w-5" />}
            </button>

            <Link to="/" className="flex items-center gap-2 shrink-0">
              <div className="flex h-8 w-8 items-center justify-center rounded-md bg-[#065f46] font-serif text-sm font-bold text-white shadow-2xs">
                CA
              </div>
              <div className="leading-tight hidden sm:block">
                <div className="font-serif text-sm font-semibold tracking-tight text-[#1c1917]">
                  {isPrincipalOrManager ? "Principal's Desk" : 'CA-PMS'}
                </div>
                <div className="text-[10px] uppercase tracking-wider text-[#78716c]">RMA &amp; Associates</div>
              </div>
            </Link>

            <nav className="hidden lg:flex items-center gap-0.5 border-l border-[#e7e5e4] pl-3">
              {visiblePrimary.map((item) => {
                const active = isActive(item.to);
                const Icon = item.icon;
                return (
                  <Link
                    key={item.to}
                    to={item.to}
                    className={cn(
                      'inline-flex items-center gap-1.5 rounded-md px-2.5 py-1.5 text-[13px] font-medium transition-colors whitespace-nowrap shrink-0',
                      active
                        ? 'bg-[#ecfdf5] text-[#065f46] font-semibold'
                        : 'text-[#57534e] hover:bg-[#faf8f5] hover:text-[#1c1917]',
                    )}
                  >
                    <Icon className="h-3.5 w-3.5 shrink-0" />
                    <span>{item.label}</span>
                  </Link>
                );
              })}

              {renderDropdown('practice', 'Practice', visiblePractice)}
              {renderDropdown('finance', 'Finance', visibleFinance)}
              {renderDropdown('admin', 'Admin', visibleAdmin)}
            </nav>
          </div>

          {/* Right Controls */}
          <div className="flex items-center gap-2 shrink-0">
            <button
              onClick={() => setSearchOpen(true)}
              title="Quick Search & Jump (Ctrl+K)"
              className="hidden md:inline-flex items-center gap-1.5 rounded-md border border-[#e7e5e4] bg-[#faf8f5] px-2.5 py-1.5 text-xs text-[#57534e] hover:border-[#065f46]/40 cursor-pointer shrink-0"
            >
              <Search className="h-3.5 w-3.5" />
              <span className="hidden xl:inline">Jump</span>
              <kbd className="rounded bg-white px-1 py-0.5 text-[10px] font-mono border border-[#e7e5e4]">Ctrl+K</kbd>
            </button>

            <div ref={notifRef} className="relative shrink-0">
              <button
                type="button"
                aria-label="Notifications"
                onClick={() => setOpenMenu(openMenu === 'notifications' ? null : 'notifications')}
                className="relative rounded-md p-2 text-[#57534e] hover:bg-[#faf8f5] cursor-pointer"
              >
                <Bell className="h-4 w-4" />
                {unreadCount > 0 && (
                  <span className="absolute right-1 top-1 flex h-3.5 min-w-3.5 items-center justify-center rounded-full bg-rose-600 px-1 text-[9px] font-bold text-white">
                    {unreadCount}
                  </span>
                )}
              </button>
              {openMenu === 'notifications' && (
                <div className="absolute right-0 top-full mt-2 z-40 w-80 rounded-xl border border-[#e7e5e4] bg-white p-3 shadow-xl">
                  <div className="flex items-center justify-between border-b border-[#e7e5e4] pb-2">
                    <span className="font-serif text-sm font-semibold text-[#1c1917]">Notifications</span>
                    {unreadCount > 0 && (
                      <button type="button" onClick={markAllRead} className="text-[11px] font-semibold text-[#065f46] hover:underline cursor-pointer">
                        Mark all read
                      </button>
                    )}
                  </div>
                  <div className="mt-2 max-h-72 overflow-y-auto divide-y divide-[#f5f5f4]">
                    {(notificationsQuery.data ?? []).length === 0 ? (
                      <div className="py-6 text-center text-xs text-[#78716c]">No notifications yet.</div>
                    ) : (
                      (notificationsQuery.data ?? []).map((n) => (
                        <button
                          key={n.id}
                          type="button"
                          onClick={() => markRead(n.id, n.actionUrl)}
                          className={cn('w-full py-2.5 text-left text-xs hover:bg-[#faf8f5] rounded px-2 cursor-pointer', !n.isRead && 'bg-[#ecfdf5]/50')}
                        >
                          <div className="font-semibold text-[#1c1917]">{n.title}</div>
                          <div className="mt-0.5 text-[11px] text-[#57534e]">{n.message}</div>
                        </button>
                      ))
                    )}
                  </div>
                </div>
              )}
            </div>

            <select
              aria-label="Financial Year"
              value={selectedFy}
              onChange={(e) => setSelectedFy(e.target.value)}
              className="h-8 rounded-md border border-[#e7e5e4] bg-[#faf8f5] px-2 text-xs font-semibold text-[#1c1917] font-mono shrink-0"
            >
              <option value="2026-27">{formatFinancialYear('2026-27')}</option>
              <option value="2025-26">{formatFinancialYear('2025-26')}</option>
            </select>

            <Link
              to="/settings/security"
              title={`${user?.fullName ?? 'Account'} • Security & MFA`}
              className="inline-flex items-center gap-2 border-l border-[#e7e5e4] pl-2.5 text-right hover:opacity-80 shrink-0"
            >
              <div className="hidden xl:block">
                <div className="text-xs font-semibold text-[#1c1917] leading-tight max-w-28 truncate">{user?.fullName}</div>
                <div className="text-[10px] text-[#78716c] leading-tight max-w-28 truncate">{user?.roles?.join(', ')}</div>
              </div>
              <div className="flex h-8 w-8 items-center justify-center rounded-full bg-[#065f46] text-xs font-semibold text-white">
                {user?.fullName?.slice(0, 2).toUpperCase() || 'CA'}
              </div>
            </Link>

            <button
              onClick={handleLogout}
              title="Sign Out"
              aria-label="Sign Out"
              className="rounded-md p-2 text-[#78716c] hover:bg-rose-50 hover:text-rose-700 cursor-pointer shrink-0"
            >
              <LogOut className="h-4 w-4" />
            </button>
          </div>
        </div>

        {/* Mobile Drawer */}
        {mobileOpen && (
          <div className="lg:hidden border-t border-[#e7e5e4] bg-white px-4 py-3 space-y-1">
            {allVisible.map((item) => {
              const Icon = item.icon;
              return (
                <Link
                  key={item.to}
                  to={item.to}
                  onClick={() => setMobileOpen(false)}
                  className={cn(
                    'flex items-center gap-2 rounded-md px-3 py-2 text-sm font-medium',
                    isActive(item.to) ? 'bg-[#ecfdf5] text-[#065f46]' : 'text-[#57534e] hover:bg-[#faf8f5]',
                  )}
                >
                  <Icon className="h-4 w-4" />
                  <span>{item.label}</span>
                </Link>
              );
            })}
            <Link
              to="/settings/security"
              onClick={() => setMobileOpen(false)}
              className="flex items-center gap-2 rounded-md px-3 py-2 text-sm font-medium text-[#57534e] hover:bg-[#faf8f5]"
            >
              <KeyRound className="h-4 w-4" />
              <span>Security &amp; MFA</span>
            </Link>
          </div>
        )}
      </header>

      {forbiddenBanner && (
        <div className="flex items-center justify-between bg-rose-700 px-6 py-2 text-xs font-medium text-white">
          <span>403 Forbidden: {forbiddenBanner}</span>
          <button onClick={dismissForbiddenBanner} className="underline hover:no-underline cursor-pointer">
            Dismiss
          </button>
        </div>
      )}

      {/* Main Content */}
      <main className="mx-auto w-full max-w-[1440px] flex-1 px-4 py-6 lg:px-8">
        <Outlet />
      </main>

      {searchOpen && (
        <div className="fixed inset-0 z-50 flex items-start justify-center bg-[#1c1917]/40 pt-24 p-4" onClick={() => setSearchOpen(false)}>
          <div className="w-full max-w-lg rounded-xl border border-[#e7e5e4] bg-white p-4 shadow-xl" onClick={(e) => e.stopPropagation()}>
            <div className="flex items-center gap-2 border-b border-[#e7e5e4] pb-2">
              <Search className="h-4 w-4 text-[#78716c]" />
              <input
                autoFocus
                value={searchTerm}
                onChange={(e) => setSearchTerm(e.target.value)}
                placeholder="Search clients, tasks, invoices, staff — or pick a screen..."
                className="w-full text-sm text-[#1c1917] outline-hidden"
              />
            </div>
            <div className="mt-2 max-h-80 overflow-y-auto space-y-1">
              {searchTerm.trim().length >= 2 && (searchQuery.data?.items ?? []).map((hit) => (
                <button
                  key={`${hit.category}-${hit.id}`}
                  onClick={() => {
                    navigate(hit.route);
                    setSearchOpen(false);
                  }}
                  className="flex w-full items-center justify-between rounded-md px-3 py-2 text-left text-xs hover:bg-[#ecfdf5] cursor-pointer"
                >
                  <div>
                    <div className="font-semibold text-[#1c1917]">{hit.title}</div>
                    <div className="text-[11px] text-[#78716c]">{hit.subtitle}</div>
                  </div>
                  <span className="rounded bg-stone-100 px-2 py-0.5 text-[10px] font-semibold text-[#57534e]">{hit.category}</span>
                </button>
              ))}
              {allVisible
                .filter((i) => !searchTerm.trim() || i.label.toLowerCase().includes(searchTerm.toLowerCase()))
                .map((item) => (
                  <button
                    key={item.to}
                    onClick={() => {
                      navigate(item.to);
                      setSearchOpen(false);
                    }}
                    className="flex w-full items-center gap-2 rounded-md px-3 py-2 text-left text-sm text-[#1c1917] hover:bg-[#ecfdf5] hover:text-[#065f46] cursor-pointer"
                  >
                    <item.icon className="h-4 w-4 text-[#065f46]" />
                    <span>{item.label}</span>
                  </button>
                ))}
            </div>
          </div>
        </div>
      )}
    </div>
  );
};
