import { describe, expect, it, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import { formatDateIN, formatFinancialYear, formatINR, isValidGstin, isValidPan } from '@/lib/format';
import { MemoryRouter } from 'react-router-dom';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { LoginPage, loginSchema } from '@/pages/auth/LoginPage';
import { clientCreateSchema } from '@/pages/clients/ClientsListPage';
import { PermissionGate } from '@/components/common/PermissionGate';
import * as AuthCtx from '@/contexts/AuthContext';

describe('Indian CA formatting utilities', () => {
  it('formats INR amounts using Indian numbering', () => {
    expect(formatINR(1234567)).toBe('₹12,34,567.00');
    expect(formatINR(0)).toBe('₹0.00');
    expect(formatINR(null)).toBe('₹0.00');
  });

  it('formats dates as DD-MMM-YYYY', () => {
    expect(formatDateIN('2026-11-26T00:00:00Z')).toBe('26-Nov-2026');
    expect(formatDateIN(null)).toBe('—');
  });

  it('formats financial years consistently', () => {
    expect(formatFinancialYear('2026-27')).toBe('FY 2026-27');
    expect(formatFinancialYear('FY 2025-26')).toBe('FY 2025-26');
  });

  it('validates synthetic Indian PAN and GSTIN patterns', () => {
    expect(isValidPan('AAACT0001A')).toBe(true);
    expect(isValidPan('BAD123')).toBe(false);
    expect(isValidGstin('24AAACT0001A1Z5')).toBe(true);
    expect(isValidGstin('24AAACT0001')).toBe(false);
  });
});

describe('Login & Client Form Zod Validation', () => {
  it('rejects invalid login email and empty password', () => {
    const bad = loginSchema.safeParse({ email: 'not-an-email', password: '' });
    expect(bad.success).toBe(false);
    const ok = loginSchema.safeParse({ email: 'partner@rma-demo.example', password: 'SecretPassword1!' });
    expect(ok.success).toBe(true);
  });

  it('validates PAN and GSTIN in client creation schema', () => {
    const badPan = clientCreateSchema.safeParse({
      name: 'Test Entity',
      clientType: 'PrivateLimitedCompany',
      pan: 'INVALID',
    });
    expect(badPan.success).toBe(false);

    const valid = clientCreateSchema.safeParse({
      name: 'Aarav Precision Engineering Pvt Ltd',
      clientType: 'PrivateLimitedCompany',
      pan: 'AAACT0001A',
      gstin: '24AAACT0001A1Z5',
    });
    expect(valid.success).toBe(true);
  });
});

describe('PermissionGate component', () => {
  it('hides restricted content and renders 403 screen when enabled', () => {
    vi.spyOn(AuthCtx, 'useAuth').mockReturnValue({
      user: null,
      isLoading: false,
      isAuthenticated: true,
      hasPermission: () => false,
      hasAnyRole: () => false,
      selectedFy: '2026-27',
      setSelectedFy: vi.fn(),
      forbiddenBanner: null,
      dismissForbiddenBanner: vi.fn(),
      logout: vi.fn(),
      refreshAuth: vi.fn(),
    });

    render(
      <PermissionGate module="Invoices" action="Approve" showForbiddenScreen>
        <div>Secret Billing Action</div>
      </PermissionGate>,
    );

    expect(screen.queryByText('Secret Billing Action')).not.toBeInTheDocument();
    expect(screen.getByText(/Access Restricted \(403\)/i)).toBeInTheDocument();
  });

  it('renders clean email/password LoginPage without quick demo profile buttons', () => {
    vi.spyOn(AuthCtx, 'useAuth').mockReturnValue({
      user: null,
      isLoading: false,
      isAuthenticated: false,
      hasPermission: () => false,
      hasAnyRole: () => false,
      selectedFy: '2026-27',
      setSelectedFy: vi.fn(),
      forbiddenBanner: null,
      dismissForbiddenBanner: vi.fn(),
      logout: vi.fn(),
      refreshAuth: vi.fn(),
    });
    const qc = new QueryClient();
    render(
      <QueryClientProvider client={qc}>
        <MemoryRouter>
          <LoginPage />
        </MemoryRouter>
      </QueryClientProvider>,
    );
    expect(screen.getByLabelText(/Work Email/i)).toBeInTheDocument();
    expect(screen.getByLabelText(/Password/i)).toBeInTheDocument();
    expect(screen.queryByText(/1-Click Team Profiles/i)).not.toBeInTheDocument();
  });
});
