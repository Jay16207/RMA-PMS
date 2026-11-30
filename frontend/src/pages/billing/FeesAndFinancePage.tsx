import React, { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CheckCircle2 } from 'lucide-react';
import { Area, AreaChart, CartesianGrid, Legend, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts';
import { Link } from 'react-router-dom';
import { apiClient, apiFetch, extractProblemMessage } from '@/api/client';
import { useAuth } from '@/contexts/AuthContext';
import { formatDateIN, formatINR } from '@/lib/format';

export const FeeArrangementsPage: React.FC = () => {
  const { hasPermission } = useAuth();
  const qc = useQueryClient();
  const canApprove = hasPermission('Engagements', 'Approve');
  const [errMsg, setErrMsg] = useState<string | null>(null);

  const { data } = useQuery({
    queryKey: ['billing-fees'],
    queryFn: async () => {
      const res = await apiFetch('/api/v1/billing/fees');
      if (!res.ok) throw new Error('Failed to load fees');
      return (await res.json()) as {
        id: string;
        engagementId: string;
        engagementName: string;
        clientId: string;
        clientName: string;
        feeType: string;
        billingFrequency: string;
        totalAmount?: number | string | null;
        hourlyRate?: number | string | null;
        retainerAmount?: number | string | null;
        effectiveFrom?: string | null;
        isApproved: boolean;
      }[];
    },
  });

  const approveMutation = useMutation({
    mutationFn: async (feeId: string) => {
      const { error } = await apiClient.PUT('/api/v1/engagements/fee-arrangements/{feeId}/approve', {
        params: { path: { feeId } },
      });
      if (error) throw new Error(extractProblemMessage(error));
    },
    onSuccess: () => {
      setErrMsg(null);
      qc.invalidateQueries({ queryKey: ['billing-fees'] });
    },
    onError: (e: Error) => setErrMsg(e.message),
  });

  return (
    <div className="space-y-6">
      <div>
        <h1 className="font-serif text-3xl font-semibold tracking-tight text-[#1c1917]">Engagement Fee Arrangements</h1>
        <p className="mt-1 text-sm text-[#57534e]">Approved fixed, retainer, hourly, and milestone fee schedules across client engagements.</p>
      </div>

      {errMsg && <div className="rounded-lg border border-red-200 bg-red-50 px-4 py-2.5 text-xs font-medium text-red-700">{errMsg}</div>}

      <div className="overflow-x-auto rounded-xl border border-[#e7e5e4] bg-white">
        <table className="min-w-full divide-y divide-[#e7e5e4] text-left text-xs">
          <thead className="bg-[#faf8f5] text-[11px] uppercase tracking-wider text-[#78716c]">
            <tr>
              <th className="px-4 py-3">Client</th>
              <th className="px-4 py-3">Engagement</th>
              <th className="px-4 py-3">Fee Structure</th>
              <th className="px-4 py-3">Effective From</th>
              <th className="px-4 py-3 text-right">Agreed Fee / Retainer</th>
              <th className="px-4 py-3">Maker-Checker Status</th>
              <th className="px-4 py-3 text-right">Action</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-[#f5f5f4]">
            {(data ?? []).map((f) => (
              <tr key={f.id}>
                <td className="px-4 py-3 font-medium text-[#1c1917]">
                  <Link to={`/clients/${f.clientId}`} className="hover:text-[#065f46] hover:underline">
                    {f.clientName}
                  </Link>
                </td>
                <td className="px-4 py-3 text-[#57534e]">{f.engagementName}</td>
                <td className="px-4 py-3">{f.feeType} ({f.billingFrequency})</td>
                <td className="px-4 py-3">{formatDateIN(f.effectiveFrom)}</td>
                <td className="px-4 py-3 text-right font-mono font-semibold tabular-nums">
                  {formatINR(f.totalAmount ?? f.retainerAmount ?? f.hourlyRate)}
                </td>
                <td className="px-4 py-3">
                  <span className={f.isApproved ? 'rounded-full bg-emerald-50 px-2 py-0.5 text-[11px] font-semibold text-emerald-700' : 'rounded-full bg-amber-50 px-2 py-0.5 text-[11px] font-semibold text-amber-800'}>
                    {f.isApproved ? 'Approved' : 'Pending Checker'}
                  </span>
                </td>
                <td className="px-4 py-3 text-right">
                  {!f.isApproved && canApprove && (
                    <button
                      type="button"
                      onClick={() => approveMutation.mutate(f.id)}
                      className="inline-flex items-center gap-1 rounded-md bg-[#065f46] px-2.5 py-1 text-[11px] font-semibold text-white cursor-pointer"
                    >
                      <CheckCircle2 className="h-3 w-3" /> Approve Fee
                    </button>
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
};

export const FinanceDashboardPage: React.FC = () => {
  const { selectedFy } = useAuth();
  const { data } = useQuery({
    queryKey: ['finance-summary', selectedFy],
    queryFn: async () => {
      const res = await apiFetch(`/api/v1/billing/finance-summary?financialYear=${encodeURIComponent(selectedFy)}`);
      if (!res.ok) throw new Error('Failed to load finance summary');
      return (await res.json()) as {
        financialYear: string;
        billingRaisedTotal: number | string;
        revenueRecognizedTotal: number | string;
        collectionsReceivedTotal: number | string;
        totalOutstanding: number | string;
        totalOverdue: number | string;
        unallocatedReceiptsTotal: number | string;
        clientAdvancesTotal: number | string;
        creditNotesTotal: number | string;
        writeOffsTotal: number | string;
        monthlyTrend: { monthLabel: string; billingRaised: number | string; revenueRecognized: number | string; collectionsReceived: number | string }[];
      };
    },
  });

  const trend = (data?.monthlyTrend ?? []).map((m) => ({
    month: m.monthLabel,
    Billing: Number(m.billingRaised) || 0,
    Revenue: Number(m.revenueRecognized) || 0,
    Collections: Number(m.collectionsReceived) || 0,
  }));

  return (
    <div className="space-y-6">
      <div>
        <h1 className="font-serif text-3xl font-semibold tracking-tight text-[#1c1917]">Finance &amp; Receivables Dashboard</h1>
        <p className="mt-1 text-sm text-[#57534e]">
          Strict separation between <strong>Billing Raised</strong>, <strong>Revenue Recognized</strong>, and <strong>Collections Received</strong>.
        </p>
      </div>

      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <div className="rounded-xl border border-[#e7e5e4] bg-white p-4">
          <div className="text-[11px] font-semibold uppercase tracking-wider text-[#78716c]">Billing Raised (Incl. GST)</div>
          <div className="mt-1 font-mono text-2xl font-bold tabular-nums text-[#1c1917]">{formatINR(data?.billingRaisedTotal)}</div>
        </div>
        <div className="rounded-xl border border-[#e7e5e4] bg-white p-4">
          <div className="text-[11px] font-semibold uppercase tracking-wider text-[#78716c]">Revenue Recognized (Excl. GST)</div>
          <div className="mt-1 font-mono text-2xl font-bold tabular-nums text-[#065f46]">{formatINR(data?.revenueRecognizedTotal)}</div>
        </div>
        <div className="rounded-xl border border-[#e7e5e4] bg-white p-4">
          <div className="text-[11px] font-semibold uppercase tracking-wider text-[#78716c]">Collections Received (Cash)</div>
          <div className="mt-1 font-mono text-2xl font-bold tabular-nums text-emerald-700">{formatINR(data?.collectionsReceivedTotal)}</div>
        </div>
        <div className="rounded-xl border border-[#e7e5e4] bg-white p-4">
          <div className="text-[11px] font-semibold uppercase tracking-wider text-[#78716c]">Total Outstanding / Overdue</div>
          <div className="mt-1 font-mono text-xl font-bold tabular-nums text-red-700">{formatINR(data?.totalOutstanding)}</div>
          <div className="font-mono text-xs text-[#78716c]">Overdue: {formatINR(data?.totalOverdue)}</div>
        </div>
      </div>

      <div className="grid grid-cols-2 gap-4 sm:grid-cols-4">
        <div className="rounded-xl border border-[#e7e5e4] bg-white p-4">
          <div className="text-[11px] uppercase text-[#78716c]">Unallocated Receipts</div>
          <div className="mt-1 font-mono text-lg font-bold">{formatINR(data?.unallocatedReceiptsTotal)}</div>
        </div>
        <div className="rounded-xl border border-[#e7e5e4] bg-white p-4">
          <div className="text-[11px] uppercase text-[#78716c]">Client Advances</div>
          <div className="mt-1 font-mono text-lg font-bold">{formatINR(data?.clientAdvancesTotal)}</div>
        </div>
        <div className="rounded-xl border border-[#e7e5e4] bg-white p-4">
          <div className="text-[11px] uppercase text-[#78716c]">Credit Notes Issued</div>
          <div className="mt-1 font-mono text-lg font-bold">{formatINR(data?.creditNotesTotal)}</div>
        </div>
        <div className="rounded-xl border border-[#e7e5e4] bg-white p-4">
          <div className="text-[11px] uppercase text-[#78716c]">Bad Debt Write-Offs</div>
          <div className="mt-1 font-mono text-lg font-bold">{formatINR(data?.writeOffsTotal)}</div>
        </div>
      </div>

      <div className="rounded-xl border border-[#e7e5e4] bg-white p-5">
        <h2 className="mb-3 font-serif text-lg font-semibold text-[#1c1917]">Monthly Billing vs Revenue vs Collections</h2>
        <div className="h-72 w-full">
          <ResponsiveContainer width="100%" height="100%">
            <AreaChart data={trend}>
              <CartesianGrid strokeDasharray="3 3" stroke="#e7e5e4" />
              <XAxis dataKey="month" tick={{ fontSize: 11 }} />
              <YAxis tick={{ fontSize: 11 }} />
              <Tooltip formatter={(val: number) => formatINR(val)} />
              <Legend />
              <Area type="monotone" dataKey="Billing" stroke="#1c1917" fill="#d6d3d1" fillOpacity={0.3} />
              <Area type="monotone" dataKey="Revenue" stroke="#065f46" fill="#065f46" fillOpacity={0.25} />
              <Area type="monotone" dataKey="Collections" stroke="#0284c7" fill="#0284c7" fillOpacity={0.2} />
            </AreaChart>
          </ResponsiveContainer>
        </div>
      </div>
    </div>
  );
};
