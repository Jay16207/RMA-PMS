import React from 'react';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { AuthProvider, useAuth } from '@/contexts/AuthContext';
import { AppShell } from '@/layouts/AppShell';
import { LoginPage } from '@/pages/auth/LoginPage';
import { MfaVerifyPage } from '@/pages/auth/MfaVerifyPage';
import { SecuritySettingsPage } from '@/pages/auth/SecuritySettingsPage';
import { DashboardPage } from '@/pages/DashboardPage';
import { UsersPage } from '@/pages/admin/UsersPage';
import { RoleMatrixPage } from '@/pages/admin/RoleMatrixPage';
import { MastersPage } from '@/pages/admin/MastersPage';
import { AuditLogsPage } from '@/pages/admin/AuditLogsPage';
import { EmployeesPage } from '@/pages/employees/EmployeesPage';
import { ClientsListPage } from '@/pages/clients/ClientsListPage';
import { ClientDetailPage } from '@/pages/clients/ClientDetailPage';
import { ClientImportPage } from '@/pages/clients/ClientImportPage';
import { TasksPage } from '@/pages/tasks/TasksPage';
import { TaskDetailPage } from '@/pages/tasks/TaskDetailPage';
import { EmployeeDashboardPage } from '@/pages/dashboards/EmployeeDashboardPage';
import { CompliancePage } from '@/pages/compliance/CompliancePage';
import { DocumentsPage } from '@/pages/documents/DocumentsPage';
import { ReviewsPage } from '@/pages/reviews/ReviewsPage';
import { InvoicesPage } from '@/pages/billing/InvoicesPage';
import { ReceiptsPage } from '@/pages/billing/ReceiptsPage';
import { AgeingPage } from '@/pages/billing/AgeingPage';
import { FeeArrangementsPage, FinanceDashboardPage } from '@/pages/billing/FeesAndFinancePage';
import { TimesheetsPage, WorkloadPage } from '@/pages/operations/TimesheetsAndWorkloadPage';
import { ManagerDashboardPage, PartnerDashboardPage } from '@/pages/dashboards/ExecutiveDashboardsPage';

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
      </BrowserRouter>
    </AuthProvider>
  </QueryClientProvider>
);

export default App;
