import React, { Suspense, lazy, type ComponentType } from 'react';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { AuthProvider, useAuth } from '@/contexts/AuthContext';
import { ErrorBoundary } from '@/components/common/ErrorBoundary';
import { AppShell } from '@/layouts/AppShell';
import { LoginPage } from '@/pages/auth/LoginPage';
import { MfaVerifyPage } from '@/pages/auth/MfaVerifyPage';
import { DashboardPage } from '@/pages/DashboardPage';

function lazyPage<K extends string, T extends Record<K, ComponentType<object>>>(
  loader: () => Promise<T>,
  exportName: K,
) {
  return lazy(() => loader().then((m) => ({ default: m[exportName] })));
}

const SecuritySettingsPage = lazyPage(() => import('@/pages/auth/SecuritySettingsPage'), 'SecuritySettingsPage');
const UsersPage = lazyPage(() => import('@/pages/admin/UsersPage'), 'UsersPage');
const RoleMatrixPage = lazyPage(() => import('@/pages/admin/RoleMatrixPage'), 'RoleMatrixPage');
const MastersPage = lazyPage(() => import('@/pages/admin/MastersPage'), 'MastersPage');
const AuditLogsPage = lazyPage(() => import('@/pages/admin/AuditLogsPage'), 'AuditLogsPage');
const EmployeesPage = lazyPage(() => import('@/pages/employees/EmployeesPage'), 'EmployeesPage');
const ClientsListPage = lazyPage(() => import('@/pages/clients/ClientsListPage'), 'ClientsListPage');
const ClientDetailPage = lazyPage(() => import('@/pages/clients/ClientDetailPage'), 'ClientDetailPage');
const ClientImportPage = lazyPage(() => import('@/pages/clients/ClientImportPage'), 'ClientImportPage');
const TasksPage = lazyPage(() => import('@/pages/tasks/TasksPage'), 'TasksPage');
const TaskDetailPage = lazyPage(() => import('@/pages/tasks/TaskDetailPage'), 'TaskDetailPage');
const EmployeeDashboardPage = lazyPage(() => import('@/pages/dashboards/EmployeeDashboardPage'), 'EmployeeDashboardPage');
const CompliancePage = lazyPage(() => import('@/pages/compliance/CompliancePage'), 'CompliancePage');
const DocumentsPage = lazyPage(() => import('@/pages/documents/DocumentsPage'), 'DocumentsPage');
const ReviewsPage = lazyPage(() => import('@/pages/reviews/ReviewsPage'), 'ReviewsPage');
const InvoicesPage = lazyPage(() => import('@/pages/billing/InvoicesPage'), 'InvoicesPage');
const ReceiptsPage = lazyPage(() => import('@/pages/billing/ReceiptsPage'), 'ReceiptsPage');
const AgeingPage = lazyPage(() => import('@/pages/billing/AgeingPage'), 'AgeingPage');
const FeeArrangementsPage = lazyPage(() => import('@/pages/billing/FeesAndFinancePage'), 'FeeArrangementsPage');
const FinanceDashboardPage = lazyPage(() => import('@/pages/billing/FeesAndFinancePage'), 'FinanceDashboardPage');
const TimesheetsPage = lazyPage(() => import('@/pages/operations/TimesheetsAndWorkloadPage'), 'TimesheetsPage');
const WorkloadPage = lazyPage(() => import('@/pages/operations/TimesheetsAndWorkloadPage'), 'WorkloadPage');
const PartnerDashboardPage = lazyPage(() => import('@/pages/dashboards/ExecutiveDashboardsPage'), 'PartnerDashboardPage');
const ManagerDashboardPage = lazyPage(() => import('@/pages/dashboards/ExecutiveDashboardsPage'), 'ManagerDashboardPage');

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      refetchOnWindowFocus: false,
      retry: 1,
    },
  },
});

const ProtectedRoute: React.FC<{ children: React.ReactNode }> = ({ children }) => {
  const { isAuthenticated, isLoading } = useAuth();
  if (isLoading) {
    return (
      <div className="flex min-h-screen items-center justify-center bg-[#faf8f5] text-sm text-[#57534e]">
        Verifying session...
      </div>
    );
  }
  if (!isAuthenticated) return <Navigate to="/login" replace />;
  return <>{children}</>;
};

export const App: React.FC = () => (
  <ErrorBoundary>
    <QueryClientProvider client={queryClient}>
      <AuthProvider>
        <BrowserRouter>
          <Suspense
            fallback={
              <div className="flex min-h-screen items-center justify-center bg-[#faf8f5] text-xs text-[#57534e]">
                Loading module...
              </div>
            }
          >
            <Routes>
              <Route path="/login" element={<LoginPage />} />
              <Route path="/mfa-verify" element={<MfaVerifyPage />} />

              <Route
                element={
                  <ProtectedRoute>
                    <AppShell />
                  </ProtectedRoute>
                }
              >
                <Route path="/" element={<DashboardPage />} />
                <Route path="/settings/security" element={<SecuritySettingsPage />} />
                <Route path="/clients" element={<ClientsListPage />} />
                <Route path="/clients/import" element={<ClientImportPage />} />
                <Route path="/clients/:id" element={<ClientDetailPage />} />
                <Route path="/tasks" element={<TasksPage />} />
                <Route path="/tasks/:id" element={<TaskDetailPage />} />
                <Route path="/dashboard/employee" element={<EmployeeDashboardPage />} />
                <Route path="/compliance" element={<CompliancePage />} />
                <Route path="/documents" element={<DocumentsPage />} />
                <Route path="/reviews" element={<ReviewsPage />} />
                <Route path="/billing/invoices" element={<InvoicesPage />} />
                <Route path="/billing/receipts" element={<ReceiptsPage />} />
                <Route path="/billing/ageing" element={<AgeingPage />} />
                <Route path="/billing/fees" element={<FeeArrangementsPage />} />
                <Route path="/dashboard/finance" element={<FinanceDashboardPage />} />
                <Route path="/timesheets" element={<TimesheetsPage />} />
                <Route path="/workload" element={<WorkloadPage />} />
                <Route path="/dashboard/partner" element={<PartnerDashboardPage />} />
                <Route path="/dashboard/manager" element={<ManagerDashboardPage />} />
                <Route path="/employees" element={<EmployeesPage />} />
                <Route path="/admin/users" element={<UsersPage />} />
                <Route path="/admin/roles" element={<RoleMatrixPage />} />
                <Route path="/admin/masters" element={<MastersPage />} />
                <Route path="/admin/audit-logs" element={<AuditLogsPage />} />
              </Route>

              <Route path="*" element={<Navigate to="/" replace />} />
            </Routes>
          </Suspense>
        </BrowserRouter>
      </AuthProvider>
    </QueryClientProvider>
  </ErrorBoundary>
);

export default App;
