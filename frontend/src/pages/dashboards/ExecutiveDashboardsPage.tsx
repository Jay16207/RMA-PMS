import React from 'react';
import { useQuery } from '@tanstack/react-query';
import { FileDown, FileSpreadsheet, Info } from 'lucide-react';
import { Bar, BarChart, CartesianGrid, Legend, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts';
import { useAuth } from '@/contexts/AuthContext';
import { formatDateIN, formatINR } from '@/lib/format';

export const PartnerDashboardPage: React.FC = () => {
  const { selectedFy, hasPermission } = useAuth();
  const canExport = hasPermission('Reports', 'Export');

  const { data } = useQuery({
    queryKey: ['partner-dashboard', selectedFy],
    queryFn: async () => {
      const res = await fetch(`/api/v1/reports/partner-dashboard?financialYear=${encodeURIComponent(selectedFy)}`, { credentials: 'include' });
      if (!res.ok) throw new Error('Failed to load Partner MIS');
      return (await res.json()) as {
        financialYear: string;
        totalBillingRaised: number | string;
        totalRevenueRecognized: number | string;
        totalCollectionsReceived: number | string;
        totalOutstanding: number | string;
        overdueReceivables: number | string;
        unbilledWorkValue: number | string;
        workInProgressValue: number | string;
        revenueTargetAmount: number | string;
        collectionEfficiencyPercent: number | string;
        overallEstimatedProfitMarginPercent: number | string;
        managementEstimateDisclaimer: string;
        monthlyBillingTrends: { monthLabel: string; billingRaised: number | string; revenueRecognized: number | string; collectionsReceived: number | string }[];
        topClientsByBilling: { label: string; amount: number | string }[];
        topClientsByOutstanding: { label: string; amount: number | string }[];
        serviceWiseRevenue: { label: string; amount: number | string }[];
        partnerWiseRevenue: { label: string; amount: number | string }[];
        clientProfitability: {
          clientId: string;
          clientName: string;
          agreedFees: number | string;
          billedAmount: number | string;
          collectedAmount: number | string;
          hoursSpent: number | string;
          estimatedInternalCost: number | string;
          estimatedMarginAmount: number | string;
          estimatedMarginPercent: number | string;
        }[];
      };
    },
  });

  const downloadMis = async (kind: 'pdf' | 'excel') => {
    const res = await fetch(`/api/v1/reports/partner-dashboard/export-${kind}?financialYear=${encodeURIComponent(selectedFy)}`, { credentials: 'include' });
    if (!res.ok) return;
    const blob = await res.blob();
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = kind === 'pdf' ? `Partner-MIS-${selectedFy}.pdf` : `Partner-MIS-${selectedFy}.xlsx`;
    a.click();
    URL.revokeObjectURL(url);
  };

  const chartData = (data?.monthlyBillingTrends ?? []).map((m) => ({
    month: m.monthLabel,
    Billing: Number(m.billingRaised) || 0,
    Revenue: Number(m.revenueRecognized) || 0,
    Collections: Number(m.collectionsReceived) || 0,
  }));

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <h1 className="font-serif text-3xl font-semibold tracking-tight text-[#1c1917]">Partner Executive MIS Dashboard</h1>
          <p className="mt-1 text-sm text-[#57534e]">16 Financial &amp; Operational KPIs across Practice Ledgers, WIP &amp; Estimated Profitability.</p>
        </div>
        {canExport && (
          <div className="flex items-center gap-2">
            <button type="button" onClick={() => downloadMis('excel')} className="inline-flex items-center gap-1.5 rounded-lg border border-[#d6d3d1] bg-white px-3.5 py-2 text-xs font-semibold hover:bg-[#faf8f5] cursor-pointer">
              <FileSpreadsheet className="h-3.5 w-3.5 text-[#065f46]" /> Export MIS (.xlsx)
            </button>
            <button type="button" onClick={() => downloadMis('pdf')} className="inline-flex items-center gap-1.5 rounded-lg bg-[#065f46] px-4 py-2 text-xs font-semibold text-white cursor-pointer">
              <FileDown className="h-3.5 w-3.5" /> Export MIS (.pdf)
            </button>
          </div>
        )}
      </div>

      {/* Primary KPI Grid */}
      <div className="grid grid-cols-2 gap-4 lg:grid-cols-5">
        <div className="rounded-xl border border-[#e7e5e4] bg-white p-4">
          <div className="text-[11px] font-semibold uppercase text-[#78716c]">Billing Raised</div>
          <div className="mt-1 font-mono text-xl font-bold">{formatINR(data?.totalBillingRaised)}</div>
        </div>
        <div className="rounded-xl border border-[#e7e5e4] bg-white p-4">
          <div className="text-[11px] font-semibold uppercase text-[#78716c]">Revenue Recognized</div>
          <div className="mt-1 font-mono text-xl font-bold text-[#065f46]">{formatINR(data?.totalRevenueRecognized)}</div>
        </div>
        <div className="rounded-xl border border-[#e7e5e4] bg-white p-4">
          <div className="text-[11px] font-semibold uppercase text-[#78716c]">Collections Received</div>
          <div className="mt-1 font-mono text-xl font-bold text-emerald-700">{formatINR(data?.totalCollectionsReceived)}</div>
          <div className="text-[11px] text-[#78716c]">Efficiency: {data?.collectionEfficiencyPercent ?? 0}%</div>
        </div>
        <div className="rounded-xl border border-[#e7e5e4] bg-white p-4">
          <div className="text-[11px] font-semibold uppercase text-[#78716c]">Outstanding / Overdue</div>
          <div className="mt-1 font-mono text-xl font-bold text-red-700">{formatINR(data?.totalOutstanding)}</div>
          <div className="text-[11px] text-[#78716c]">Overdue: {formatINR(data?.overdueReceivables)}</div>
        </div>
        <div className="rounded-xl border border-[#e7e5e4] bg-white p-4">
          <div className="text-[11px] font-semibold uppercase text-[#78716c]">Unbilled / WIP / Target</div>
          <div className="mt-1 font-mono text-sm font-bold">{formatINR(data?.unbilledWorkValue)} Unbilled</div>
          <div className="font-mono text-xs text-[#57534e]">WIP: {formatINR(data?.workInProgressValue)}</div>
          <div className="text-[10px] text-[#78716c]">Target: {formatINR(data?.revenueTargetAmount)}</div>
        </div>
      </div>

      {/* Trends + Top Rankings */}
      <div className="grid grid-cols-1 gap-5 lg:grid-cols-12">
        <div className="rounded-xl border border-[#e7e5e4] bg-white p-5 lg:col-span-7">
          <h2 className="mb-3 font-serif text-lg font-semibold text-[#1c1917]">Monthly Billing, Revenue &amp; Collection Trends</h2>
          <div className="h-64 w-full">
            <ResponsiveContainer width="100%" height="100%">
              <BarChart data={chartData}>
                <CartesianGrid strokeDasharray="3 3" stroke="#e7e5e4" />
                <XAxis dataKey="month" tick={{ fontSize: 11 }} />
                <YAxis tick={{ fontSize: 11 }} />
                <Tooltip formatter={(val: number) => formatINR(val)} />
                <Legend />
                <Bar dataKey="Billing" fill="#1c1917" />
                <Bar dataKey="Revenue" fill="#065f46" />
                <Bar dataKey="Collections" fill="#0284c7" />
              </BarChart>
            </ResponsiveContainer>
          </div>
        </div>

        <div className="rounded-xl border border-[#e7e5e4] bg-white p-5 lg:col-span-5 space-y-4">
          <div>
            <h3 className="text-xs font-semibold uppercase tracking-wider text-[#78716c]">Top Clients by Billing</h3>
            <div className="mt-2 space-y-1.5 text-xs">
              {(data?.topClientsByBilling ?? []).map((x) => (
                <div key={x.label} className="flex justify-between">
                  <span className="truncate pr-2 text-[#1c1917]">{x.label}</span>
                  <span className="font-mono font-semibold">{formatINR(x.amount)}</span>
                </div>
              ))}
            </div>
          </div>
          <div className="border-t border-[#e7e5e4] pt-3">
            <h3 className="text-xs font-semibold uppercase tracking-wider text-[#78716c]">Top Clients by Outstanding</h3>
            <div className="mt-2 space-y-1.5 text-xs">
              {(data?.topClientsByOutstanding ?? []).map((x) => (
                <div key={x.label} className="flex justify-between">
                  <span className="truncate pr-2 text-[#1c1917]">{x.label}</span>
                  <span className="font-mono font-semibold text-red-700">{formatINR(x.amount)}</span>
                </div>
              ))}
            </div>
          </div>
        </div>
      </div>

      {/* Profitability Table with Management Estimate Tag */}
      <div className="rounded-xl border border-[#e7e5e4] bg-white p-5 space-y-3">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <div className="flex items-center gap-2">
            <h2 className="font-serif text-lg font-semibold text-[#1c1917]">Client Profitability Analysis</h2>
            <span className="inline-flex items-center gap-1 rounded-full border border-amber-300 bg-amber-50 px-2.5 py-0.5 text-[11px] font-semibold text-amber-900">
              <Info className="h-3 w-3" /> Management Estimate
            </span>
          </div>
          <div className="font-mono text-xs font-bold text-[#065f46]">
            Firm Est. Margin: {data?.overallEstimatedProfitMarginPercent ?? 0}%
          </div>
        </div>
        <p className="text-xs text-[#78716c]">{data?.managementEstimateDisclaimer}</p>

        <div className="overflow-x-auto">
          <table className="min-w-full divide-y divide-[#e7e5e4] text-left text-xs">
            <thead className="bg-[#faf8f5] text-[11px] uppercase tracking-wider text-[#78716c]">
              <tr>
                <th className="px-3 py-2.5">Client</th>
                <th className="px-3 py-2.5 text-right">Agreed Fees</th>
                <th className="px-3 py-2.5 text-right">Billed</th>
                <th className="px-3 py-2.5 text-right">Collected</th>
                <th className="px-3 py-2.5 text-right">Hours</th>
                <th className="px-3 py-2.5 text-right">Est. Cost*</th>
                <th className="px-3 py-2.5 text-right">Est. Margin*</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-[#f5f5f4]">
              {(data?.clientProfitability ?? []).map((p) => (
                <tr key={p.clientId}>
                  <td className="px-3 py-2.5 font-medium text-[#1c1917]">{p.clientName}</td>
                  <td className="px-3 py-2.5 text-right font-mono">{formatINR(p.agreedFees)}</td>
                  <td className="px-3 py-2.5 text-right font-mono">{formatINR(p.billedAmount)}</td>
                  <td className="px-3 py-2.5 text-right font-mono text-[#065f46]">{formatINR(p.collectedAmount)}</td>
                  <td className="px-3 py-2.5 text-right font-mono">{p.hoursSpent}h</td>
                  <td className="px-3 py-2.5 text-right font-mono">{formatINR(p.estimatedInternalCost)}</td>
                  <td className="px-3 py-2.5 text-right font-mono font-semibold text-[#065f46]">
                    {formatINR(p.estimatedMarginAmount)} ({p.estimatedMarginPercent}%)
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>
    </div>
  );
};

export const ManagerDashboardPage: React.FC = () => {
  const { data } = useQuery({
    queryKey: ['manager-dashboard'],
    queryFn: async () => {
      const res = await fetch('/api/v1/reports/manager-dashboard', { credentials: 'include' });
      if (!res.ok) throw new Error('Failed to load Manager dashboard');
      return (await res.json()) as {
        totalTeamTasks: number;
        overdueTasks: number;
        pendingReviews: number;
        blockedTasks: number;
        awaitingClientFollowUps: number;
        teamHoursLoggedThisMonth: number | string;
        upcomingDeadlines: { id: string; title: string; clientName: string; dueDate?: string | null; status: string; assigneeName?: string | null }[];
      };
    },
  });

  return (
    <div className="space-y-6">
      <div>
        <h1 className="font-serif text-3xl font-semibold tracking-tight text-[#1c1917]">Engagement Manager Control View</h1>
        <p className="mt-1 text-sm text-[#57534e]">Team delivery velocity, blockers, pending reviews, and upcoming statutory deadlines.</p>
      </div>

      <div className="grid grid-cols-2 gap-4 lg:grid-cols-6">
        <div className="rounded-xl border border-[#e7e5e4] bg-white p-4">
          <div className="text-[11px] uppercase text-[#78716c]">Team Open Tasks</div>
          <div className="mt-1 font-mono text-2xl font-bold">{data?.totalTeamTasks ?? 0}</div>
        </div>
        <div className="rounded-xl border border-[#e7e5e4] bg-white p-4">
          <div className="text-[11px] uppercase text-[#78716c]">Overdue</div>
          <div className="mt-1 font-mono text-2xl font-bold text-red-700">{data?.overdueTasks ?? 0}</div>
        </div>
        <div className="rounded-xl border border-[#e7e5e4] bg-white p-4">
          <div className="text-[11px] uppercase text-[#78716c]">Pending Reviews</div>
          <div className="mt-1 font-mono text-2xl font-bold text-[#065f46]">{data?.pendingReviews ?? 0}</div>
        </div>
        <div className="rounded-xl border border-[#e7e5e4] bg-white p-4">
          <div className="text-[11px] uppercase text-[#78716c]">Blocked Tasks</div>
          <div className="mt-1 font-mono text-2xl font-bold text-amber-700">{data?.blockedTasks ?? 0}</div>
        </div>
        <div className="rounded-xl border border-[#e7e5e4] bg-white p-4">
          <div className="text-[11px] uppercase text-[#78716c]">Client Follow-Ups</div>
          <div className="mt-1 font-mono text-2xl font-bold">{data?.awaitingClientFollowUps ?? 0}</div>
        </div>
        <div className="rounded-xl border border-[#e7e5e4] bg-white p-4">
          <div className="text-[11px] uppercase text-[#78716c]">Month Hours</div>
          <div className="mt-1 font-mono text-2xl font-bold">{data?.teamHoursLoggedThisMonth ?? 0}h</div>
        </div>
      </div>

      <div className="rounded-xl border border-[#e7e5e4] bg-white p-5">
        <h2 className="mb-3 font-serif text-lg font-semibold text-[#1c1917]">Upcoming 14-Day Deadlines</h2>
        <div className="divide-y divide-[#f5f5f4] text-xs">
          {(data?.upcomingDeadlines ?? []).map((t) => (
            <div key={t.id} className="flex items-center justify-between py-2.5">
              <div>
                <div className="font-medium text-[#1c1917]">{t.title}</div>
                <div className="text-[#78716c]">{t.clientName} • Assignee: {t.assigneeName || 'Unassigned'}</div>
              </div>
              <div className="text-right font-mono">
                <div className="font-semibold text-[#065f46]">{formatDateIN(t.dueDate)}</div>
                <div className="text-[10px] text-[#78716c]">{t.status}</div>
              </div>
            </div>
          ))}
        </div>
      </div>
    </div>
  );
};
