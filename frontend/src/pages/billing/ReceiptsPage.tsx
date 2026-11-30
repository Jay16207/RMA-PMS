import React, { useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ArrowRightLeft, Banknote, FileDown, Plus, Undo2 } from 'lucide-react';
import { apiClient, apiFetch, extractProblemMessage } from '@/api/client';
import { useAuth } from '@/contexts/AuthContext';
import { formatDateIN, formatINR } from '@/lib/format';

interface ReceiptDto {
  id: string;
  receiptNumber: string;
  clientId: string;
  clientName: string;
  receiptDate: string;
  paymentMode: string;
  referenceNo?: string | null;
  bankName?: string | null;
  amount: number | string;
  allocatedAmount: number | string;
  unallocatedAmount: number | string;
  refundedAmount: number | string;
  isAdvance: boolean;
  recordedByName: string;
  allocations: { id: string; invoiceId: string; invoiceNumber: string; allocatedAmount: number | string }[];
}

interface InvoiceMini {
  id: string;
  invoiceNumber: string;
  clientId: string;
  balanceAmount: number | string;
}

export const ReceiptsPage: React.FC = () => {
  const { hasPermission } = useAuth();
  const qc = useQueryClient();
  const canCreate = hasPermission('Receipts', 'Create');
  const canEdit = hasPermission('Receipts', 'Edit');
  const canApprove = hasPermission('Receipts', 'Approve');

  const [open, setOpen] = useState(false);
  const [clientId, setClientId] = useState('');
  const [amount, setAmount] = useState('25000');
  const [mode, setMode] = useState('BankTransfer');
  const [refNo, setRefNo] = useState('');
  const [bankName, setBankName] = useState('HDFC Bank Current A/C');
  const [allocMap, setAllocMap] = useState<Record<string, string>>({});
  const [banner, setBanner] = useState<string | null>(null);
  const [errorMsg, setErrorMsg] = useState<string | null>(null);

  // Allocate Existing Advance Modal
  const [allocTarget, setAllocTarget] = useState<ReceiptDto | null>(null);
  const [advAllocMap, setAdvAllocMap] = useState<Record<string, string>>({});

  // Refund Modal
  const [refundTarget, setRefundTarget] = useState<ReceiptDto | null>(null);
  const [refundAmount, setRefundAmount] = useState('');
  const [refundReason, setRefundReason] = useState('');

  const receiptsQuery = useQuery({
    queryKey: ['billing-receipts'],
    queryFn: async () => {
      const res = await apiFetch('/api/v1/billing/receipts');
      if (!res.ok) throw new Error('Failed to load receipts');
      return (await res.json()) as ReceiptDto[];
    },
  });

  const clientsQuery = useQuery({
    queryKey: ['clients-mini-receipts'],
    queryFn: async () => {
      const { data } = await apiClient.GET('/api/v1/clients', { params: { query: { page: 1, pageSize: 100 } } });
      return data?.data ?? [];
    },
  });

  const activeClientForInvoices = allocTarget ? allocTarget.clientId : clientId;
  const openInvoicesQuery = useQuery({
    queryKey: ['client-open-invoices', activeClientForInvoices],
    enabled: !!activeClientForInvoices && (open || !!allocTarget),
    queryFn: async () => {
      const res = await apiFetch(`/api/v1/billing/invoices?clientId=${activeClientForInvoices}`);
      if (!res.ok) return [];
      const list = (await res.json()) as InvoiceMini[];
      return list.filter((i) => Number(i.balanceAmount) > 0);
    },
  });

  const allocTotal = useMemo(
    () => Object.values(allocMap).reduce((sum, v) => sum + (Number(v) || 0), 0),
    [allocMap],
  );
  const remaining = Math.max(0, (Number(amount) || 0) - allocTotal);

  const createMutation = useMutation({
    mutationFn: async () => {
      const allocations = Object.entries(allocMap)
        .filter(([, v]) => Number(v) > 0)
        .map(([invoiceId, v]) => ({ invoiceId, amount: Number(v) }));
      const res = await apiFetch('/api/v1/billing/receipts', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          clientId,
          amount: Number(amount),
          paymentMode: mode,
          referenceNo: refNo || null,
          bankName: bankName || null,
          isAdvance: allocations.length === 0,
          allocations,
        }),
      });
      if (!res.ok) throw new Error(extractProblemMessage(await res.json().catch(() => null)));
      return res.json();
    },
    onSuccess: (rec) => {
      setBanner(`Receipt ${rec.receiptNumber} recorded (${formatINR(rec.amount)}).`);
      setErrorMsg(null);
      setOpen(false);
      setAllocMap({});
      qc.invalidateQueries({ queryKey: ['billing-receipts'] });
      qc.invalidateQueries({ queryKey: ['billing-invoices'] });
    },
    onError: (e: Error) => setErrorMsg(e.message),
  });

  const allocateExistingMutation = useMutation({
    mutationFn: async () => {
      if (!allocTarget) throw new Error('No receipt selected');
      const allocations = Object.entries(advAllocMap)
        .filter(([, v]) => Number(v) > 0)
        .map(([invoiceId, v]) => ({ invoiceId, amount: Number(v) }));
      const res = await apiFetch(`/api/v1/billing/receipts/${allocTarget.id}/allocate`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ allocations }),
      });
      if (!res.ok) throw new Error(extractProblemMessage(await res.json().catch(() => null)));
      return res.json();
    },
    onSuccess: (rec) => {
      setBanner(`Allocated funds from ${rec.receiptNumber}. Remaining unallocated: ${formatINR(rec.unallocatedAmount)}.`);
      setErrorMsg(null);
      setAllocTarget(null);
      setAdvAllocMap({});
      qc.invalidateQueries({ queryKey: ['billing-receipts'] });
      qc.invalidateQueries({ queryKey: ['billing-invoices'] });
    },
    onError: (e: Error) => setErrorMsg(e.message),
  });

  const refundMutation = useMutation({
    mutationFn: async () => {
      if (!refundTarget) throw new Error('No receipt selected');
      const res = await apiFetch(`/api/v1/billing/receipts/${refundTarget.id}/refund`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ refundAmount: Number(refundAmount), reason: refundReason }),
      });
      if (!res.ok) throw new Error(extractProblemMessage(await res.json().catch(() => null)));
      return res.json();
    },
    onSuccess: (rec) => {
      setBanner(`Recorded refund of ${formatINR(refundAmount)} on ${rec.receiptNumber}.`);
      setErrorMsg(null);
      setRefundTarget(null);
      setRefundReason('');
      qc.invalidateQueries({ queryKey: ['billing-receipts'] });
    },
    onError: (e: Error) => setErrorMsg(e.message),
  });

  const downloadStatement = async (cId: string) => {
    const res = await apiFetch(`/api/v1/billing/clients/${cId}/statement-pdf`);
    if (!res.ok) return setErrorMsg('Statement export failed.');
    const blob = await res.blob();
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = 'client-statement.pdf';
    a.click();
    URL.revokeObjectURL(url);
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <h1 className="font-serif text-3xl font-semibold tracking-tight text-[#1c1917]">Receipts &amp; Multi-Invoice Allocations</h1>
          <p className="mt-1 text-sm text-[#57534e]">
            Record NEFT/UPI/Cheque collections, split across open invoices without over-allocation, and manage client advances/refunds.
          </p>
        </div>
        {canCreate && (
          <button
            type="button"
            onClick={() => {
              setClientId(clientsQuery.data?.[0]?.id ?? '');
              setOpen(true);
            }}
            className="inline-flex items-center gap-1.5 rounded-lg bg-[#065f46] px-4 py-2 text-xs font-semibold text-white cursor-pointer"
          >
            <Plus className="h-3.5 w-3.5" /> Record Receipt
          </button>
        )}
      </div>

      {banner && <div className="rounded-lg border border-emerald-200 bg-[#ecfdf5] px-4 py-2.5 text-xs font-medium text-[#065f46]">{banner}</div>}
      {errorMsg && <div className="rounded-lg border border-red-200 bg-red-50 px-4 py-2.5 text-xs font-medium text-red-700">{errorMsg}</div>}

      <div className="overflow-x-auto rounded-xl border border-[#e7e5e4] bg-white">
        <table className="min-w-full divide-y divide-[#e7e5e4] text-left text-xs">
          <thead className="bg-[#faf8f5] text-[11px] font-semibold uppercase tracking-wider text-[#78716c]">
            <tr>
              <th className="px-4 py-3">Receipt No</th>
              <th className="px-4 py-3">Client</th>
              <th className="px-4 py-3">Date / Mode</th>
              <th className="px-4 py-3">Allocated Invoices</th>
              <th className="px-4 py-3 text-right">Amount</th>
              <th className="px-4 py-3 text-right">Unallocated</th>
              <th className="px-4 py-3 text-right">Actions</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-[#f5f5f4]">
            {(receiptsQuery.data ?? []).map((r) => (
              <tr key={r.id} className="hover:bg-[#faf8f5]/70">
                <td className="px-4 py-3 font-mono font-semibold text-[#065f46]">{r.receiptNumber}</td>
                <td className="px-4 py-3 font-medium text-[#1c1917]">{r.clientName}</td>
                <td className="px-4 py-3 text-[#57534e]">
                  <div>{formatDateIN(r.receiptDate)} • {r.paymentMode}</div>
                  {r.referenceNo && <div className="font-mono text-[10px]">{r.referenceNo}</div>}
                </td>
                <td className="px-4 py-3">
                  {r.allocations.length === 0 ? (
                    <span className="rounded-full bg-amber-50 px-2 py-0.5 text-[10px] font-semibold text-amber-800">Advance / Unallocated</span>
                  ) : (
                    r.allocations.map((a) => (
                      <div key={a.id} className="font-mono text-[11px] text-[#57534e]">
                        {a.invoiceNumber}: {formatINR(a.allocatedAmount)}
                      </div>
                    ))
                  )}
                </td>
                <td className="px-4 py-3 text-right font-mono font-semibold tabular-nums">{formatINR(r.amount)}</td>
                <td className="px-4 py-3 text-right font-mono tabular-nums text-amber-700">{formatINR(r.unallocatedAmount)}</td>
                <td className="px-4 py-3 text-right space-x-1.5 whitespace-nowrap">
                  {Number(r.unallocatedAmount) > 0 && canEdit && (
                    <button
                      type="button"
                      onClick={() => { setAllocTarget(r); setAdvAllocMap({}); }}
                      className="inline-flex items-center gap-1 rounded-md border border-[#065f46]/30 bg-[#ecfdf5] px-2 py-1 text-[11px] font-semibold text-[#065f46] cursor-pointer"
                    >
                      <ArrowRightLeft className="h-3 w-3" /> Allocate
                    </button>
                  )}
                  {Number(r.unallocatedAmount) > 0 && canApprove && (
                    <button
                      type="button"
                      onClick={() => { setRefundTarget(r); setRefundAmount(String(r.unallocatedAmount)); setRefundReason(''); }}
                      className="inline-flex items-center gap-1 rounded-md border border-rose-200 px-2 py-1 text-[11px] font-medium text-rose-700 cursor-pointer"
                    >
                      <Undo2 className="h-3 w-3" /> Refund
                    </button>
                  )}
                  <button type="button" onClick={() => downloadStatement(r.clientId)} className="inline-flex items-center gap-1 rounded-md border border-[#d6d3d1] px-2 py-1 text-[11px] font-medium hover:bg-[#faf8f5] cursor-pointer">
                    <FileDown className="h-3 w-3" /> Statement
                  </button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      {/* New Receipt Modal */}
      {open && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4">
          <div className="w-full max-w-lg rounded-xl border border-[#e7e5e4] bg-white p-5 shadow-xl space-y-3 text-xs">
            <h2 className="flex items-center gap-2 font-serif text-lg font-semibold text-[#1c1917]">
              <Banknote className="h-4 w-4 text-[#065f46]" /> Record Receipt &amp; Allocate
            </h2>
            <div className="grid grid-cols-2 gap-3">
              <div>
                <label className="block font-medium text-[#57534e]">Client</label>
                <select value={clientId} onChange={(e) => { setClientId(e.target.value); setAllocMap({}); }} className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2">
                  {(clientsQuery.data ?? []).map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
                </select>
              </div>
              <div>
                <label className="block font-medium text-[#57534e]">Amount Received (INR ₹)</label>
                <input type="number" value={amount} onChange={(e) => setAmount(e.target.value)} className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2.5 font-mono" />
              </div>
              <div>
                <label className="block font-medium text-[#57534e]">Mode</label>
                <select value={mode} onChange={(e) => setMode(e.target.value)} className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2">
                  <option value="BankTransfer">NEFT / RTGS / IMPS</option>
                  <option value="UPI">UPI</option>
                  <option value="Cheque">Cheque</option>
                </select>
              </div>
              <div>
                <label className="block font-medium text-[#57534e]">Reference / UTR</label>
                <input value={refNo} onChange={(e) => setRefNo(e.target.value)} placeholder="UTR / Chq No." className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2.5 font-mono" />
              </div>
            </div>

            <div>
              <label className="block font-medium text-[#57534e]">Bank Account</label>
              <input value={bankName} onChange={(e) => setBankName(e.target.value)} className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2.5" />
            </div>

            <div className="rounded-lg border border-[#e7e5e4] bg-[#faf8f5] p-3 space-y-2">
              <div className="flex justify-between font-semibold">
                <span>Allocate Against Open Invoices</span>
                <span className="font-mono text-[#065f46]">Unallocated Advance: {formatINR(remaining)}</span>
              </div>
              {(openInvoicesQuery.data ?? []).length === 0 ? (
                <p className="text-[11px] text-[#78716c]">No open invoices for this client; receipt will be recorded as Client Advance.</p>
              ) : (
                (openInvoicesQuery.data ?? []).map((inv) => (
                  <div key={inv.id} className="flex items-center justify-between gap-3">
                    <div>
                      <span className="font-mono font-semibold">{inv.invoiceNumber}</span>
                      <span className="ml-2 text-[#78716c]">Due: {formatINR(inv.balanceAmount)}</span>
                    </div>
                    <input
                      type="number"
                      value={allocMap[inv.id] ?? ''}
                      onChange={(e) => setAllocMap({ ...allocMap, [inv.id]: e.target.value })}
                      placeholder="0.00"
                      className="h-8 w-28 rounded border border-[#d6d3d1] bg-white px-2 text-right font-mono"
                    />
                  </div>
                ))
              )}
            </div>

            <div className="flex justify-end gap-2 pt-2">
              <button type="button" onClick={() => setOpen(false)} className="rounded-lg border border-[#d6d3d1] px-3 py-1.5 font-medium cursor-pointer">Cancel</button>
              <button
                type="button"
                disabled={allocTotal > (Number(amount) || 0) || createMutation.isPending}
                onClick={() => createMutation.mutate()}
                className="rounded-lg bg-[#065f46] px-4 py-1.5 font-semibold text-white disabled:opacity-40 cursor-pointer"
              >
                Save Receipt
              </button>
            </div>
          </div>
        </div>
      )}

      {/* Allocate Existing Advance Modal */}
      {allocTarget && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4">
          <div className="w-full max-w-md rounded-xl border border-[#e7e5e4] bg-white p-5 shadow-xl space-y-3 text-xs">
            <h2 className="font-serif text-lg font-semibold text-[#1c1917]">Allocate Unallocated Advance — {allocTarget.receiptNumber}</h2>
            <p className="text-[#57534e]">Available to allocate: <strong className="font-mono text-[#065f46]">{formatINR(allocTarget.unallocatedAmount)}</strong></p>
            <div className="space-y-2 max-h-64 overflow-y-auto">
              {(openInvoicesQuery.data ?? []).length === 0 ? (
                <p className="text-[#78716c]">No open invoices found for {allocTarget.clientName}.</p>
              ) : (
                (openInvoicesQuery.data ?? []).map((inv) => (
                  <div key={inv.id} className="flex items-center justify-between gap-2 rounded border border-[#e7e5e4] p-2">
                    <div>
                      <div className="font-mono font-semibold">{inv.invoiceNumber}</div>
                      <div className="text-[11px] text-[#78716c]">Due: {formatINR(inv.balanceAmount)}</div>
                    </div>
                    <input
                      type="number"
                      value={advAllocMap[inv.id] ?? ''}
                      onChange={(e) => setAdvAllocMap({ ...advAllocMap, [inv.id]: e.target.value })}
                      placeholder="0.00"
                      className="h-8 w-28 rounded border border-[#d6d3d1] px-2 text-right font-mono"
                    />
                  </div>
                ))
              )}
            </div>
            <div className="flex justify-end gap-2 pt-2">
              <button type="button" onClick={() => setAllocTarget(null)} className="rounded-lg border border-[#d6d3d1] px-3 py-1.5 font-medium cursor-pointer">Cancel</button>
              <button type="button" disabled={allocateExistingMutation.isPending} onClick={() => allocateExistingMutation.mutate()} className="rounded-lg bg-[#065f46] px-4 py-1.5 font-semibold text-white cursor-pointer">
                Apply Allocation
              </button>
            </div>
          </div>
        </div>
      )}

      {/* Refund Advance Modal */}
      {refundTarget && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4">
          <div className="w-full max-w-md rounded-xl border border-[#e7e5e4] bg-white p-5 shadow-xl space-y-3 text-xs">
            <h2 className="font-serif text-lg font-semibold text-[#1c1917]">Refund Client Advance — {refundTarget.receiptNumber}</h2>
            <div>
              <label className="block font-medium text-[#57534e]">Refund Amount (Max {formatINR(refundTarget.unallocatedAmount)})</label>
              <input type="number" value={refundAmount} onChange={(e) => setRefundAmount(e.target.value)} className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2.5 font-mono" />
            </div>
            <div>
              <label className="block font-medium text-[#57534e]">Refund Reference / Reason *</label>
              <input value={refundReason} onChange={(e) => setRefundReason(e.target.value)} placeholder="NEFT refund reference / client request" className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2.5" />
            </div>
            <div className="flex justify-end gap-2 pt-2">
              <button type="button" onClick={() => setRefundTarget(null)} className="rounded-lg border border-[#d6d3d1] px-3 py-1.5 font-medium cursor-pointer">Cancel</button>
              <button type="button" disabled={!refundReason.trim() || refundMutation.isPending} onClick={() => refundMutation.mutate()} className="rounded-lg bg-rose-700 px-4 py-1.5 font-semibold text-white cursor-pointer">
                Confirm Refund
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
};
