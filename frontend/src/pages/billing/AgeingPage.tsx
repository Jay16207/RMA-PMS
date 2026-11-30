import React from 'react';
import { useQuery } from '@tanstack/react-query';
import { Bar, BarChart, CartesianGrid, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts';
import { apiFetch } from '@/api/client';
import { formatDateIN, formatINR } from '@/lib/format';

interface AgeingReport {
  totalOutstanding: number | string;
  totalOverdue: number | string;
  buckets: { bucket: string; invoiceCount: number; outstandingAmount: number | string }[];
  rows: {
    invoiceId: string;
    invoiceNumber: string;
    clientName: string;
    invoiceDate: string;
    dueDate: string;
    daysOverdue: number;
    bucket: string;
    totalAmount: number | string;
    paidAndAdjusted: number | string;
    outstandingAmount: number | string;
  }[];
}

export const AgeingPage: React.FC = () => {
  const { data } = useQuery({
    queryKey: ['billing-ageing'],
    queryFn: async () => {
      const res = await apiFetch('/api/v1/billing/ageing');
      if (!res.ok) throw new Error('Failed to load ageing');
      return (await res.json()) as AgeingReport;
    },
  });

  const chartData = (data?.buckets ?? []).map((b) => ({
    bucket: b.bucket,
    amount: Number(b.outstandingAmount) || 0,
  }));

  return (
    <div className="space-y-6">
      <div>
        <h1 className="font-serif text-3xl font-semibold tracking-tight text-[#1c1917]">Receivables Ageing Engine</h1>
        <p className="mt-1 text-sm text-[#57534e]">
          Live ageing buckets (Not Due, 0–30, 31–60, 61–90, 91–180, &gt;180 Days) reconciled with invoice ledgers.
        </p>
      </div>

      <div className="grid grid-cols-2 gap-4 sm:grid-cols-3 lg:grid-cols-6">
        {(data?.buckets ?? []).map((b) => (
          <div key={b.bucket} className="rounded-xl border border-[#e7e5e4] bg-white p-4">
            <div className="text-[11px] font-semibold uppercase tracking-wider text-[#78716c]">{b.bucket} Days</div>
            <div className="mt-1 font-mono text-lg font-bold tabular-nums text-[#1c1917]">{formatINR(b.outstandingAmount)}</div>
            <div className="text-[11px] text-[#78716c]">{b.invoiceCount} invoice(s)</div>
          </div>
        ))}
      </div>

      <div className="rounded-xl border border-[#e7e5e4] bg-white p-5">
        <div className="mb-3 flex items-center justify-between">
          <h2 className="font-serif text-lg font-semibold text-[#1c1917]">Ageing Distribution Chart</h2>
          <div className="font-mono text-xs font-semibold text-red-700">
            Total Overdue: {formatINR(data?.totalOverdue)} / Total Outstanding: {formatINR(data?.totalOutstanding)}
          </div>
        </div>
        <div className="h-64 w-full">
          <ResponsiveContainer width="100%" height="100%">
            <BarChart data={chartData}>
              <CartesianGrid strokeDasharray="3 3" stroke="#e7e5e4" />
              <XAxis dataKey="bucket" tick={{ fontSize: 11 }} />
              <YAxis tick={{ fontSize: 11 }} />
              <Tooltip formatter={(val: number) => formatINR(val)} />
              <Bar dataKey="amount" fill="#065f46" radius={[4, 4, 0, 0]} />
            </BarChart>
          </ResponsiveContainer>
        </div>
      </div>

      <div className="overflow-x-auto rounded-xl border border-[#e7e5e4] bg-white">
        <table className="min-w-full divide-y divide-[#e7e5e4] text-left text-xs">
          <thead className="bg-[#faf8f5] text-[11px] uppercase tracking-wider text-[#78716c]">
            <tr>
              <th className="px-4 py-3">Invoice</th>
              <th className="px-4 py-3">Client</th>
              <th className="px-4 py-3">Due Date</th>
              <th className="px-4 py-3">Days Overdue</th>
              <th className="px-4 py-3 text-right">Billed</th>
              <th className="px-4 py-3 text-right">Paid / Adj</th>
              <th className="px-4 py-3 text-right">Outstanding</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-[#f5f5f4]">
            {(data?.rows ?? []).map((r) => (
              <tr key={r.invoiceId}>
                <td className="px-4 py-3 font-mono font-semibold text-[#065f46]">{r.invoiceNumber}</td>
                <td className="px-4 py-3 font-medium text-[#1c1917]">{r.clientName}</td>
                <td className="px-4 py-3">{formatDateIN(r.dueDate)}</td>
                <td className="px-4 py-3 font-mono font-semibold text-red-700">{r.daysOverdue}d ({r.bucket})</td>
                <td className="px-4 py-3 text-right font-mono tabular-nums">{formatINR(r.totalAmount)}</td>
                <td className="px-4 py-3 text-right font-mono tabular-nums text-[#065f46]">{formatINR(r.paidAndAdjusted)}</td>
                <td className="px-4 py-3 text-right font-mono font-bold tabular-nums">{formatINR(r.outstandingAmount)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
};
