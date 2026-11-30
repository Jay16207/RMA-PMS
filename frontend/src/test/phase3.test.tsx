import { describe, expect, it, vi } from 'vitest';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { MemoryRouter } from 'react-router-dom';
import { fireEvent, render, screen } from '@testing-library/react';
import { TASK_STATUSES } from '@/pages/tasks/TasksPage';
import { StatusBadge } from '@/components/common/StatusBadge';
import { DashboardPage } from '@/pages/DashboardPage';
import { AssignWorkModal } from '@/components/tasks/AssignWorkModal';
import * as AuthCtx from '@/contexts/AuthContext';

describe('Phase 3 Task Workflow & Option 2A Role Desks', () => {
  it('exposes all 12 configurable CA-PMS task statuses', () => {
    expect(TASK_STATUSES).toHaveLength(12);
    expect(TASK_STATUSES).toContain('AwaitingClientInfo');
    expect(TASK_STATUSES).toContain('ReworkRequired');
    expect(TASK_STATUSES).toContain('FiledDelivered');
  });

  it('renders readable labels on StatusBadge', () => {
    render(<StatusBadge status="AwaitingClientInfo" />);
    expect(screen.getByText('Awaiting Client Info')).toBeInTheDocument();
  });

  it("renders Principal's Desk with Assign Work launcher, Flexible Billing, and Collection Radar for Partner", () => {
    vi.spyOn(AuthCtx, 'useAuth').mockReturnValue({
      user: {
        id: 'u-1',
        email: 'partner@rma-demo.example',
        fullName: 'CA Rajesh Mehta',
        designation: 'Partner',
        employeeCode: 'EMP-001',
        firmId: 'f-1',
        branchId: null,
        isActive: true,
        twoFactorEnabled: false,
        lastLoginAt: null,
        roles: ['Partner'],
        permissions: [],
      },
      isLoading: false,
      isAuthenticated: true,
      hasPermission: () => true,
      hasAnyRole: (...roles) => roles.includes('Partner'),
      selectedFy: '2026-27',
      setSelectedFy: vi.fn(),
      forbiddenBanner: null,
      dismissForbiddenBanner: vi.fn(),
      logout: vi.fn(),
      refreshAuth: vi.fn(),
    });

    const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    render(
      <QueryClientProvider client={qc}>
        <MemoryRouter>
          <DashboardPage />
        </MemoryRouter>
      </QueryClientProvider>,
    );

    expect(screen.getByText("Principal's Desk")).toBeInTheDocument();
    expect(screen.getByText('Open Assign Work Window')).toBeInTheDocument();
    expect(screen.getByText(/Ready for Approval & Flexible Billing/i)).toBeInTheDocument();
    expect(screen.getByText('Collection Follow-Up Radar')).toBeInTheDocument();
  });

  it('walks through 3-step box selector (Employee -> Clients -> Predefined Work)', () => {
    const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    render(
      <QueryClientProvider client={qc}>
        <AssignWorkModal
          open
          onClose={vi.fn()}
          selectedFy="2026-27"
          onSuccess={vi.fn()}
          employees={[
            {
              id: 'e-1',
              userId: 'u-art',
              fullName: 'Ananya Joshi',
              email: 'article1@rma-demo.example',
              employeeType: 'ArticleAssistant',
              employeeCode: 'ART-001',
              department: 'Audit',
              joiningDate: null,
              enrollmentNo: null,
              articleshipStart: null,
              articleshipEnd: null,
              reportingManagerId: null,
              reportingManagerName: null,
              assignedPartnerId: null,
              assignedPartnerName: null,
              principalId: null,
              hourlyCostRate: 250,
              isCostRateManagementEstimate: true,
              hourlyBillingRate: 750,
              weeklyCapacityHours: 40,
              isBillable: true,
              employmentStatus: 'Active',
              skills: null,
            },
          ]}
          clients={[
            {
              id: 'c-1',
              clientCode: 'CL-001',
              name: 'Aarav Precision Engineering Pvt Ltd',
              clientType: 'PrivateLimitedCompany',
              status: 'Active',
              primaryContactName: null,
              primaryContactEmail: null,
              primaryPan: 'AAACT0001A',
              primaryGstin: '24AAACT0001A1Z5',
              city: 'Ahmedabad',
              state: 'Gujarat',
              assignedPartnerId: null,
              assignedPartnerName: null,
              assignedManagerId: null,
              assignedManagerName: null,
              createdAt: '2026-01-01T00:00:00Z',
            },
          ]}
        />
      </QueryClientProvider>,
    );

    // Step 1: Select employee box
    fireEvent.click(screen.getByText('Ananya Joshi'));
    fireEvent.click(screen.getByText(/Next: Select Client\(s\)/i));

    // Step 2: Select client box
    fireEvent.click(screen.getByText('Aarav Precision Engineering Pvt Ltd'));
    fireEvent.click(screen.getByText(/Next: Select Work Pack/i));

    // Step 3: Predefined work packs visible
    expect(screen.getByText('GST Monthly Pack (GSTR-1 / 3B / 2B Recon)')).toBeInTheDocument();
    expect(screen.getByText('Confirm & Assign Work')).toBeInTheDocument();
  });

  it('renders limited My Desk without Assign Work or Collection Radar for EmployeeArticle', () => {
    vi.spyOn(AuthCtx, 'useAuth').mockReturnValue({
      user: {
        id: 'u-2',
        email: 'article1@rma-demo.example',
        fullName: 'Ananya Joshi',
        designation: 'Article Assistant',
        employeeCode: 'ART-001',
        firmId: 'f-1',
        branchId: null,
        isActive: true,
        twoFactorEnabled: false,
        lastLoginAt: null,
        roles: ['EmployeeArticle'],
        permissions: [{ module: 'Tasks', action: 'View' }],
      },
      isLoading: false,
      isAuthenticated: true,
      hasPermission: (m, a) => m === 'Tasks' && a === 'View',
      hasAnyRole: () => false,
      selectedFy: '2026-27',
      setSelectedFy: vi.fn(),
      forbiddenBanner: null,
      dismissForbiddenBanner: vi.fn(),
      logout: vi.fn(),
      refreshAuth: vi.fn(),
    });

    const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
    render(
      <QueryClientProvider client={qc}>
        <MemoryRouter>
          <DashboardPage />
        </MemoryRouter>
      </QueryClientProvider>,
    );

    expect(screen.getByText('My Desk')).toBeInTheDocument();
    expect(screen.queryByText('Open Assign Work Window')).not.toBeInTheDocument();
    expect(screen.queryByText('Collection Follow-Up Radar')).not.toBeInTheDocument();
  });
});
