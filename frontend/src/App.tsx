import React, { Suspense, lazy } from 'react';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { AuthProvider, useAuth } from '@/contexts/AuthContext';
import { AppShell } from '@/layouts/AppShell';
import { LoginPage } from '@/pages/auth/LoginPage';
import { MfaVerifyPage } from '@/pages/auth/MfaVerifyPage';
import { DashboardPage } from '@/pages/DashboardPage';

const SecuritySettingsPage = lazy(() => import('@/pages/auth/SecuritySettingsPage').then((m) => ({ default: m.SecuritySettingsPage })));
const UsersPage = lazy(() => import('@/pages/admin/UsersPage').then((m) => ({ default: m.UsersPage })));
const RoleMatrixPage = lazy(() => import('@/pages/admin/RoleMatrixPage').then((m) => ({ default: m.RoleMatrixPage })));
const MastersPage = lazy(() => import('@/pages/admin/MastersPage').then((m) => ({ default: m.MastersPage })));
const AuditLogsPage = lazy(() => import('@/pages/admin/AuditLogsPage').then((m) => ({ default: m.AuditLogsPage })));
const EmployeesPage = lazy(() => import('@/pages/employees/EmployeesPage').then((m) => ({ default: m.EmployeesPage })));
const ClientsListPage = lazy(() => import('@/pages/clients/ClientsListPage').then((m) => ({ default: m.ClientsListPage })));
const ClientDetailPage = lazy(() => import('@/pages/clients/ClientDetailPage').then((m) => ({ default: m.ClientDetailPage })));
const ClientImportPage = lazy(() => import('@/pages/clients/ClientImportPage').then((m) => ({ default: m.ClientImportPage })));
const TasksPage = lazy(() => import('@/pages/tasks/TasksPage').then((m) => ({ default: m.TasksPage })));
const TaskDetailPage = lazy(() => import('@/pages/tasks/TaskDetailPage').then((m) => ({ default: m.TaskDetailPage })));
const EmployeeDashboardPage = lazy(() => import('@/pages/dashboards/EmployeeDashboardPage').then((m) => ({ default: m.EmployeeDashboardPage })));
const CompliancePage = lazy(() => import('@/pages/compliance/CompliancePage').then((m) => ({ default: m.CompliancePage })));
const DocumentsPage = lazy(() => import('@/pages/documents/DocumentsPage').then((m) => ({ default: m.DocumentsPage })));
const ReviewsPage = lazy(() => import('@/pages/reviews/ReviewsPage').then((m) => ({ default: m.ReviewsPage })));
const InvoicesPage = lazy(() => import('@/pages/billing/InvoicesPage').then((m) => ({ default: m.InvoicesPage })));
const ReceiptsPage = lazy(() => import('@/pages/billing/ReceiptsPage').then((m) => ({ default: m.ReceiptsPage })));
const AgeingPage = lazy(() => import('@/pages/billing/AgeingPage').then((m) => ({ default: m.AgeingPage })));
const FeeArrangementsPage = lazy(() => import('@/pages/billing/FeesAndFinancePage').then((m) => ({ default: m.FeeArrangementsPage })));
const FinanceDashboardPage = lazy(() => import('@/pages/billing/FeesAndFinancePage').then((m) => ({ default: m.FinanceDashboardPage })));
const TimesheetsPage = lazy(() => import('@/pages/operations/TimesheetsAndWorkloadPage').then((m) => ({ default: m.TimesheetsPage })));
const WorkloadPage = lazy(() => import('@/pages/operations/TimesheetsAndWorkloadPage').then((m) => ({ default: m.WorkloadPage })));
const PartnerDashboardPage = lazy(() => import('@/pages/dashboards/ExecutiveDashboardsPage').then((m) => ({ default: m.PartnerDashboardPage })));
const ManagerDashboardPage = lazy(() => import('@/pages/dashboards/ExecutiveDashboardsPage').then((m) => ({ default: m.ManagerDashboardPage })));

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
      <div className="flex min-h-screen items-center justify-center bg-slate-50 text-sm text-slate-500">
        Verifying session...
      </div>
    );
  }
  if (!isAuthenticated) return <Navigate to="/login" replace />;
  return <>{children}</>;
};

export const App: React.FC = () => (
  <QueryClientProvider client={queryClient}>
    <AuthProvider>
      <BrowserRouter>
        <Suspense fallback={<div className="flex min-h-screen items-center justify-center bg-[#faf8f5] text-xs text-[#57534e]">Loading module...</div>}>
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
);

export default App;
