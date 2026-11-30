import React, { useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Ban, CheckCircle2, FileDown, FilePlus2, Plus, ReceiptText, Send, ShieldAlert, Trash2 } from 'lucide-react';
import { apiClient, apiFetch, extractProblemMessage } from '@/api/client';
import { useAuth } from '@/contexts/AuthContext';
import { formatDateIN, formatINR } from '@/lib/format';
import { cn } from '@/lib/utils';

interface InvoiceListItem {
  id: string;
  invoiceNumber: string;
  clientId: string;
  clientName: string;
  billToGstin?: string | null;
  billToStateCode: string;
  isInterState: boolean;
  invoiceDate: string;
  dueDate: string;
  financialYear: string;
  status: string;
  subTotal: number | string;
  taxableAmount: number | string;
  cgstAmount: number | string;
  sgstAmount: number | string;
  igstAmount: number | string;
  totalAmount: number | string;
  paidAmount: number | string;
  balanceAmount: number | string;
  preparerId: string;
  preparerName: string;
  approverName?: string | null;
}

interface CreditDebitNoteItem {
  id: string;
  noteNumber: string;
  noteType: string;
  invoiceId: string;
  invoiceNumber: string;
  clientId: string;
  clientName: string;
  noteDate: string;
  reason: string;
  taxableAmount: number | string;
  totalAmount: number | string;
  status: string;
  preparerId: string;
  preparerName: string;
  approverName?: string | null;
}

interface LineInput {
  description: string;
  hsnSacCode: string;
  quantity: number;
  unitPrice: number;
  discountAmount: number;
  gstRatePercent: number;
}

export const InvoicesPage: React.FC = () => {
  const { user, hasPermission, selectedFy } = useAuth();
  const qc = useQueryClient();
  const canCreate = hasPermission('Invoices', 'Create');
  const canApprove = hasPermission('Invoices', 'Approve');
  const canCancel = hasPermission('Invoices', 'Cancel');
  const canWriteOff = hasPermission('WriteOffs', 'Approve');
  const canExport = hasPermission('Invoices', 'Export');
  const canApproveCn = hasPermission('CreditNotes', 'Approve');

  const [viewTab, setViewTab] = useState<'invoices' | 'notes'>('invoices');
  const [statusFilter, setStatusFilter] = useState('');
  const [banner, setBanner] = useState<string | null>(null);
  const [errorMsg, setErrorMsg] = useState<string | null>(null);

  // Builder Modal
  const [builderOpen, setBuilderOpen] = useState(false);
  const [clientId, setClientId] = useState('');
  const [posState, setPosState] = useState('24');
  const [dueDate, setDueDate] = useState(() => new Date(Date.now() + 15 * 86400000).toISOString().slice(0, 10));
  const [notes, setNotes] = useState('');
  const [lines, setLines] = useState<LineInput[]>([
    { description: 'Professional Audit / Compliance Retainer Fee', hsnSacCode: '998221', quantity: 1, unitPrice: 25000, discountAmount: 0, gstRatePercent: 18 },
  ]);

  // Credit/Debit Note Modal
  const [cnInvoice, setCnInvoice] = useState<InvoiceListItem | null>(null);
  const [cnType, setCnType] = useState<'CreditNote' | 'DebitNote'>('CreditNote');
  const [cnReason, setCnReason] = useState('');
  const [cnTaxable, setCnTaxable] = useState('5000');

  // Write-Off / Cancel Modal
  const [reasonModal, setReasonModal] = useState<{ inv: InvoiceListItem; mode: 'write-off' | 'cancel' } | null>(null);
  const [actionReason, setActionReason] = useState('');

  const invoicesQuery = useQuery({
    queryKey: ['billing-invoices', statusFilter, selectedFy],
    queryFn: async () => {
      const p = new URLSearchParams();
      if (selectedFy) p.set('financialYear', selectedFy);
      if (statusFilter) p.set('status', statusFilter);
      const res = await apiFetch(`/api/v1/billing/invoices?${p.toString()}`);
      if (!res.ok) throw new Error('Failed to load invoices');
      return (await res.json()) as InvoiceListItem[];
    },
  });

  const notesQuery = useQuery({
    queryKey: ['billing-credit-notes'],
    enabled: hasPermission('CreditNotes', 'View'),
    queryFn: async () => {
      const res = await apiFetch('/api/v1/billing/credit-notes');
      if (!res.ok) throw new Error('Failed to load credit/debit notes');
      return (await res.json()) as CreditDebitNoteItem[];
    },
  });

  const clientsQuery = useQuery({
    queryKey: ['clients-mini-invoices'],
    queryFn: async () => {
      const { data } = await apiClient.GET('/api/v1/clients', { params: { query: { page: 1, pageSize: 100 } } });
      return data?.data ?? [];
    },
  });

  const preview = useMemo(() => {
    const inter = posState.trim() !== '24';
    let taxable = 0;
    let gst = 0;
    lines.forEach((l) => {
      const g = l.quantity * l.unitPrice;
      const t = Math.max(0, g - l.discountAmount);
      taxable += t;
      gst += (t * l.gstRatePercent) / 100;
    });
    const cgst = inter ? 0 : gst / 2;
    const sgst = inter ? 0 : gst - cgst;
    const igst = inter ? gst : 0;
    return { inter, taxable, cgst, sgst, igst, total: taxable + gst };
  }, [lines, posState]);

  const createMutation = useMutation({
    mutationFn: async (submitForApproval: boolean) => {
      const res = await apiFetch('/api/v1/billing/invoices', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          clientId,
          placeOfSupplyStateCode: posState,
          dueDate,
          financialYear: selectedFy,
          notes,
          submitForApproval,
          lineItems: lines,
        }),
      });
      if (!res.ok) throw new Error(extractProblemMessage(await res.json().catch(() => null)));
      return res.json();
    },
    onSuccess: (created) => {
      setBanner(`GST Invoice ${created.invoiceNumber} created (${created.status}).`);
      setErrorMsg(null);
      setBuilderOpen(false);
      qc.invalidateQueries({ queryKey: ['billing-invoices'] });
    },
    onError: (e: Error) => setErrorMsg(e.message),
  });

  const actionMutation = useMutation({
    mutationFn: async ({ id, action }: { id: string; action: 'submit' | 'approve' }) => {
      const res = await apiFetch(`/api/v1/billing/invoices/${id}/${action}`, { method: 'POST' });
      if (!res.ok) throw new Error(extractProblemMessage(await res.json().catch(() => null)));
      return res.json();
    },
    onSuccess: (inv) => {
      setBanner(`Invoice ${inv.invoiceNumber} updated to ${inv.status}.`);
      setErrorMsg(null);
      qc.invalidateQueries({ queryKey: ['billing-invoices'] });
    },
    onError: (e: Error) => setErrorMsg(e.message),
  });

  const writeOffCancelMutation = useMutation({
    mutationFn: async () => {
      if (!reasonModal) throw new Error('No invoice selected');
      const res = await apiFetch(`/api/v1/billing/invoices/${reasonModal.inv.id}/${reasonModal.mode}`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ reason: actionReason }),
      });
      if (!res.ok) throw new Error(extractProblemMessage(await res.json().catch(() => null)));
      return res.json();
    },
    onSuccess: (inv) => {
      setBanner(`Invoice ${inv.invoiceNumber} updated to ${inv.status}.`);
      setErrorMsg(null);
      setReasonModal(null);
      setActionReason('');
      qc.invalidateQueries({ queryKey: ['billing-invoices'] });
    },
    onError: (e: Error) => setErrorMsg(e.message),
  });

  const cnMutation = useMutation({
    mutationFn: async () => {
      if (!cnInvoice) throw new Error('No invoice selected');
      const res = await apiFetch('/api/v1/billing/credit-notes', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ noteType: cnType, invoiceId: cnInvoice.id, reason: cnReason, taxableAmount: Number(cnTaxable), gstRatePercent: 18 }),
      });
      if (!res.ok) throw new Error(extractProblemMessage(await res.json().catch(() => null)));
      return res.json();
    },
    onSuccess: (cnObj) => {
      setBanner(`${cnObj.noteType} ${cnObj.noteNumber} raised for maker-checker approval.`);
      setErrorMsg(null);
      setCnInvoice(null);
      setCnReason('');
      qc.invalidateQueries({ queryKey: ['billing-credit-notes'] });
    },
    onError: (e: Error) => setErrorMsg(e.message),
  });

  const approveCnMutation = useMutation({
    mutationFn: async (noteId: string) => {
      const res = await apiFetch(`/api/v1/billing/credit-notes/${noteId}/approve`, { method: 'POST' });
      if (!res.ok) throw new Error(extractProblemMessage(await res.json().catch(() => null)));
      return res.json();
    },
    onSuccess: (cnObj) => {
      setBanner(`${cnObj.noteNumber} approved & ledger adjusted.`);
      setErrorMsg(null);
      qc.invalidateQueries({ queryKey: ['billing-credit-notes'] });
      qc.invalidateQueries({ queryKey: ['billing-invoices'] });
    },
    onError: (e: Error) => setErrorMsg(e.message),
  });

  const downloadPdf = async (inv: InvoiceListItem) => {
    const res = await apiFetch(`/api/v1/billing/invoices/${inv.id}/pdf`);
    if (!res.ok) return setErrorMsg('PDF generation denied or failed.');
    const blob = await res.blob();
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `${inv.invoiceNumber.replace(/\//g, '-')}.pdf`;
    a.click();
    URL.revokeObjectURL(url);
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <h1 className="font-serif text-3xl font-semibold tracking-tight text-[#1c1917]">GST Invoices &amp; Credit Notes</h1>
          <p className="mt-1 text-sm text-[#57534e]">
            Automatic Gujarat (24) Intra-State CGST+SGST vs Inter-State IGST calculation, Maker-Checker issuance &amp; QuestPDF downloads.
          </p>
        </div>
        {canCreate && (
          <button
            type="button"
            onClick={() => {
              const first = clientsQuery.data?.[0];
              setClientId(first?.id ?? '');
              setPosState('24');
              setBuilderOpen(true);
            }}
            className="inline-flex items-center gap-1.5 rounded-lg bg-[#065f46] px-4 py-2 text-xs font-semibold text-white hover:bg-[#064e3b] cursor-pointer"
          >
            <FilePlus2 className="h-3.5 w-3.5" /> New GST Invoice
          </button>
        )}
      </div>

      {banner && <div className="rounded-lg border border-emerald-200 bg-[#ecfdf5] px-4 py-2.5 text-xs font-medium text-[#065f46]">{banner}</div>}
      {errorMsg && <div className="rounded-lg border border-red-200 bg-red-50 px-4 py-2.5 text-xs font-medium text-red-700">{errorMsg}</div>}

      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="flex gap-1.5 rounded-xl border border-[#e7e5e4] bg-white p-1.5">
          <button
            type="button"
            onClick={() => setViewTab('invoices')}
            className={cn('rounded-lg px-3 py-1.5 text-xs font-semibold cursor-pointer', viewTab === 'invoices' ? 'bg-[#065f46] text-white' : 'text-[#57534e]')}
          >
            Invoices Ledger
          </button>
          <button
            type="button"
            onClick={() => setViewTab('notes')}
            className={cn('rounded-lg px-3 py-1.5 text-xs font-semibold cursor-pointer', viewTab === 'notes' ? 'bg-[#065f46] text-white' : 'text-[#57534e]')}
          >
            Credit &amp; Debit Notes ({(notesQuery.data ?? []).length})
          </button>
        </div>

        {viewTab === 'invoices' && (
          <div className="flex flex-wrap gap-1.5 rounded-xl border border-[#e7e5e4] bg-white p-1.5">
            {['', 'Draft', 'PendingApproval', 'Issued', 'PartiallyPaid', 'Paid', 'WrittenOff', 'Cancelled'].map((st) => (
              <button
                key={st || 'all'}
                type="button"
                onClick={() => setStatusFilter(st)}
                className={cn('rounded-lg px-2.5 py-1 text-xs font-semibold cursor-pointer', statusFilter === st ? 'bg-[#065f46] text-white' : 'text-[#57534e] hover:bg-[#faf8f5]')}
              >
                {st || 'All'}
              </button>
            ))}
          </div>
        )}
      </div>

      {viewTab === 'invoices' ? (
        <div className="overflow-x-auto rounded-xl border border-[#e7e5e4] bg-white">
          <table className="min-w-full divide-y divide-[#e7e5e4] text-left text-xs">
            <thead className="bg-[#faf8f5] text-[11px] font-semibold uppercase tracking-wider text-[#78716c]">
              <tr>
                <th className="px-4 py-3">Invoice No</th>
                <th className="px-4 py-3">Client / Tax Regime</th>
                <th className="px-4 py-3">Dates</th>
                <th className="px-4 py-3">Status</th>
                <th className="px-4 py-3 text-right">Taxable</th>
                <th className="px-4 py-3 text-right">GST</th>
                <th className="px-4 py-3 text-right">Total</th>
                <th className="px-4 py-3 text-right">Balance Due</th>
                <th className="px-4 py-3 text-right">Actions</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-[#f5f5f4]">
              {(invoicesQuery.data ?? []).map((inv) => {
                const isSelfMaker = user?.id === inv.preparerId;
                const gstTotal = Number(inv.cgstAmount) + Number(inv.sgstAmount) + Number(inv.igstAmount);
                return (
                  <tr key={inv.id} className="hover:bg-[#faf8f5]/70">
                    <td className="px-4 py-3 font-mono font-semibold text-[#065f46]">{inv.invoiceNumber}</td>
                    <td className="px-4 py-3">
                      <div className="font-medium text-[#1c1917]">{inv.clientName}</div>
                      <div className="text-[11px] text-[#78716c]">{inv.isInterState ? `Inter-State IGST (POS ${inv.billToStateCode})` : `Intra-State CGST+SGST (${inv.billToStateCode})`}</div>
                    </td>
                    <td className="px-4 py-3 text-[#57534e]">
                      <div>{formatDateIN(inv.invoiceDate)}</div>
                      <div className="text-[10px]">Due {formatDateIN(inv.dueDate)}</div>
                    </td>
                    <td className="px-4 py-3">
                      <span className={cn(
                        'rounded-full px-2 py-0.5 text-[11px] font-semibold',
                        inv.status === 'Paid' ? 'bg-emerald-50 text-emerald-700' : inv.status === 'Issued' || inv.status === 'PartiallyPaid' ? 'bg-blue-50 text-blue-700' : inv.status === 'Cancelled' || inv.status === 'WrittenOff' ? 'bg-stone-100 text-stone-600' : 'bg-amber-50 text-amber-800',
                      )}>
                        {inv.status}
                      </span>
                    </td>
                    <td className="px-4 py-3 text-right font-mono tabular-nums">{formatINR(inv.taxableAmount)}</td>
                    <td className="px-4 py-3 text-right font-mono tabular-nums text-[#57534e]">{formatINR(gstTotal)}</td>
                    <td className="px-4 py-3 text-right font-mono font-semibold tabular-nums">{formatINR(inv.totalAmount)}</td>
                    <td className="px-4 py-3 text-right font-mono font-semibold tabular-nums text-red-700">{formatINR(inv.balanceAmount)}</td>
                    <td className="px-4 py-3 text-right space-x-1 whitespace-nowrap">
                      {inv.status === 'Draft' && (
                        <button
                          type="button"
                          onClick={() => actionMutation.mutate({ id: inv.id, action: 'submit' })}
                          className="inline-flex items-center gap-1 rounded-md border border-[#d6d3d1] px-2 py-1 text-[11px] font-medium cursor-pointer"
                        >
                          <Send className="h-3 w-3" /> Submit
                        </button>
                      )}
                      {(inv.status === 'PendingApproval' || inv.status === 'Draft') && canApprove && (
                        <button
                          type="button"
                          disabled={isSelfMaker}
                          title={isSelfMaker ? 'Maker-checker: preparer cannot self-approve invoice' : 'Approve & issue GST invoice'}
                          onClick={() => actionMutation.mutate({ id: inv.id, action: 'approve' })}
                          className="inline-flex items-center gap-1 rounded-md bg-[#065f46] px-2.5 py-1 text-[11px] font-semibold text-white disabled:opacity-40 cursor-pointer"
                        >
                          <CheckCircle2 className="h-3 w-3" /> Approve
                        </button>
                      )}
                      {(inv.status === 'Issued' || inv.status === 'PartiallyPaid') && (
                        <>
                          <button
                            type="button"
                            onClick={() => { setCnType('CreditNote'); setCnInvoice(inv); }}
                            className="inline-flex items-center gap-1 rounded-md border border-[#d6d3d1] px-2 py-1 text-[11px] font-medium hover:bg-[#faf8f5] cursor-pointer"
                          >
                            <ReceiptText className="h-3 w-3" /> CN/DN
                          </button>
                          {canWriteOff && Number(inv.balanceAmount) > 0 && (
                            <button
                              type="button"
                              disabled={isSelfMaker}
                              title={isSelfMaker ? 'Maker-checker: preparer cannot write off own invoice' : 'Write off remaining balance'}
                              onClick={() => { setReasonModal({ inv, mode: 'write-off' }); setActionReason(''); }}
                              className="inline-flex items-center gap-1 rounded-md border border-amber-200 px-2 py-1 text-[11px] font-medium text-amber-800 hover:bg-amber-50 disabled:opacity-40 cursor-pointer"
                            >
                              <ShieldAlert className="h-3 w-3" /> Write-Off
                            </button>
                          )}
                        </>
                      )}
                      {inv.status !== 'Cancelled' && inv.status !== 'WrittenOff' && Number(inv.paidAmount) === 0 && canCancel && (
                        <button
                          type="button"
                          disabled={isSelfMaker && inv.status !== 'Draft'}
                          onClick={() => { setReasonModal({ inv, mode: 'cancel' }); setActionReason(''); }}
                          className="inline-flex items-center gap-1 rounded-md border border-red-200 px-2 py-1 text-[11px] font-medium text-red-700 hover:bg-red-50 disabled:opacity-40 cursor-pointer"
                        >
                          <Ban className="h-3 w-3" /> Cancel
                        </button>
                      )}
                      {canExport && (
                        <button
                          type="button"
                          onClick={() => downloadPdf(inv)}
                          className="inline-flex items-center gap-1 rounded-md border border-[#065f46]/30 bg-[#ecfdf5] px-2 py-1 text-[11px] font-semibold text-[#065f46] cursor-pointer"
                        >
                          <FileDown className="h-3 w-3" /> PDF
                        </button>
                      )}
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      ) : (
        <div className="overflow-x-auto rounded-xl border border-[#e7e5e4] bg-white">
          <table className="min-w-full divide-y divide-[#e7e5e4] text-left text-xs">
            <thead className="bg-[#faf8f5] text-[11px] font-semibold uppercase tracking-wider text-[#78716c]">
              <tr>
                <th className="px-4 py-3">Note No</th>
                <th className="px-4 py-3">Type &amp; Invoice</th>
                <th className="px-4 py-3">Client</th>
                <th className="px-4 py-3">Reason</th>
                <th className="px-4 py-3">Status</th>
                <th className="px-4 py-3 text-right">Total (Incl. GST)</th>
                <th className="px-4 py-3 text-right">Approval</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-[#f5f5f4]">
              {(notesQuery.data ?? []).map((n) => {
                const isSelf = user?.id === n.preparerId;
                return (
                  <tr key={n.id}>
                    <td className="px-4 py-3 font-mono font-semibold text-[#065f46]">{n.noteNumber}</td>
                    <td className="px-4 py-3">{n.noteType} → <span className="font-mono">{n.invoiceNumber}</span></td>
                    <td className="px-4 py-3 font-medium">{n.clientName}</td>
                    <td className="px-4 py-3 text-[#57534e]">{n.reason}</td>
                    <td className="px-4 py-3">
                      <span className={cn('rounded-full px-2 py-0.5 text-[11px] font-semibold', n.status === 'Issued' ? 'bg-emerald-50 text-emerald-700' : 'bg-amber-50 text-amber-800')}>
                        {n.status}
                      </span>
                    </td>
                    <td className="px-4 py-3 text-right font-mono font-semibold">{formatINR(n.totalAmount)}</td>
                    <td className="px-4 py-3 text-right">
                      {n.status === 'PendingApproval' && canApproveCn && (
                        <button
                          type="button"
                          disabled={isSelf}
                          title={isSelf ? 'Maker-checker: preparer cannot self-approve note' : 'Approve & issue'}
                          onClick={() => approveCnMutation.mutate(n.id)}
                          className="inline-flex items-center gap-1 rounded-md bg-[#065f46] px-2.5 py-1 text-[11px] font-semibold text-white disabled:opacity-40 cursor-pointer"
                        >
                          <CheckCircle2 className="h-3 w-3" /> Approve
                        </button>
                      )}
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      )}

      {/* Invoice Builder Modal */}
      {builderOpen && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4 overflow-y-auto">
          <div className="w-full max-w-2xl rounded-xl border border-[#e7e5e4] bg-white p-5 shadow-xl space-y-4 text-xs">
            <h2 className="font-serif text-xl font-semibold text-[#1c1917]">New GST Invoice Builder</h2>
            <div className="grid grid-cols-3 gap-3">
              <div>
                <label className="block font-medium text-[#57534e]">Client</label>
                <select value={clientId} onChange={(e) => setClientId(e.target.value)} className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2">
                  {(clientsQuery.data ?? []).map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
                </select>
              </div>
              <div>
                <label className="block font-medium text-[#57534e]">Place of Supply (State Code)</label>
                <input value={posState} onChange={(e) => setPosState(e.target.value)} className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2.5 font-mono" />
              </div>
              <div>
                <label className="block font-medium text-[#57534e]">Due Date</label>
                <input type="date" value={dueDate} onChange={(e) => setDueDate(e.target.value)} className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2.5" />
              </div>
            </div>

            <div className="space-y-2">
              <div className="flex items-center justify-between">
                <span className="font-semibold text-[#1c1917]">Line Items</span>
                <button
                  type="button"
                  onClick={() => setLines([...lines, { description: 'Advisory Fee', hsnSacCode: '998231', quantity: 1, unitPrice: 5000, discountAmount: 0, gstRatePercent: 18 }])}
                  className="inline-flex items-center gap-1 text-[#065f46] font-semibold cursor-pointer"
                >
                  <Plus className="h-3.5 w-3.5" /> Add Row
                </button>
              </div>
              {lines.map((l, idx) => (
                <div key={idx} className="grid grid-cols-12 gap-2 items-center rounded-lg border border-[#e7e5e4] bg-[#faf8f5] p-2">
                  <input value={l.description} onChange={(e) => { const n = [...lines]; n[idx].description = e.target.value; setLines(n); }} className="col-span-5 h-8 rounded border border-[#d6d3d1] bg-white px-2" />
                  <input value={l.hsnSacCode} onChange={(e) => { const n = [...lines]; n[idx].hsnSacCode = e.target.value; setLines(n); }} className="col-span-2 h-8 rounded border border-[#d6d3d1] bg-white px-2 font-mono" placeholder="SAC" />
                  <input type="number" value={l.unitPrice} onChange={(e) => { const n = [...lines]; n[idx].unitPrice = Number(e.target.value); setLines(n); }} className="col-span-2 h-8 rounded border border-[#d6d3d1] bg-white px-2 font-mono text-right" />
                  <input type="number" value={l.gstRatePercent} onChange={(e) => { const n = [...lines]; n[idx].gstRatePercent = Number(e.target.value); setLines(n); }} className="col-span-2 h-8 rounded border border-[#d6d3d1] bg-white px-2 font-mono text-right" />
                  <button type="button" onClick={() => lines.length > 1 && setLines(lines.filter((_, i) => i !== idx))} className="col-span-1 flex justify-center text-[#78716c] hover:text-red-600 cursor-pointer">
                    <Trash2 className="h-3.5 w-3.5" />
                  </button>
                </div>
              ))}
            </div>

            <div className="rounded-lg border border-[#e7e5e4] bg-[#faf8f5] p-3 flex flex-wrap justify-between gap-4">
              <div>
                <div className="font-semibold text-[#065f46]">
                  {preview.inter ? 'Inter-State Supply (IGST)' : 'Intra-State Gujarat (CGST + SGST)'}
                </div>
                <div className="text-[11px] text-[#57534e]">Firm State Code: 24 vs Client POS: {posState}</div>
              </div>
              <div className="text-right font-mono space-y-0.5">
                <div>Taxable: {formatINR(preview.taxable)}</div>
                {preview.inter ? <div>IGST: {formatINR(preview.igst)}</div> : <div>CGST: {formatINR(preview.cgst)} | SGST: {formatINR(preview.sgst)}</div>}
                <div className="text-sm font-bold text-[#065f46]">Grand Total: {formatINR(preview.total)}</div>
              </div>
            </div>

            <input value={notes} onChange={(e) => setNotes(e.target.value)} placeholder="Invoice notes / bank instructions..." className="h-9 w-full rounded-md border border-[#d6d3d1] px-2.5" />

            <div className="flex justify-end gap-2">
              <button type="button" onClick={() => setBuilderOpen(false)} className="rounded-lg border border-[#d6d3d1] px-3 py-1.5 font-medium cursor-pointer">Cancel</button>
              <button type="button" onClick={() => createMutation.mutate(false)} className="rounded-lg border border-[#065f46] px-3.5 py-1.5 font-semibold text-[#065f46] cursor-pointer">Save Draft</button>
              <button type="button" onClick={() => createMutation.mutate(true)} className="rounded-lg bg-[#065f46] px-4 py-1.5 font-semibold text-white cursor-pointer">Submit for Partner Approval</button>
            </div>
          </div>
        </div>
      )}

      {/* Credit / Debit Note Modal */}
      {cnInvoice && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4">
          <div className="w-full max-w-md rounded-xl border border-[#e7e5e4] bg-white p-5 shadow-xl space-y-3 text-xs">
            <h2 className="font-serif text-lg font-semibold text-[#1c1917]">Raise Adjustment Note — {cnInvoice.invoiceNumber}</h2>
            <div>
              <label className="block font-medium text-[#57534e]">Note Type</label>
              <select value={cnType} onChange={(e) => setCnType(e.target.value as 'CreditNote' | 'DebitNote')} className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2">
                <option value="CreditNote">Credit Note (Reduce Receivable)</option>
                <option value="DebitNote">Debit Note (Additional Fee)</option>
              </select>
            </div>
            <div>
              <label className="block font-medium text-[#57534e]">Taxable Amount (INR ₹)</label>
              <input type="number" value={cnTaxable} onChange={(e) => setCnTaxable(e.target.value)} className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2.5 font-mono" />
            </div>
            <div>
              <label className="block font-medium text-[#57534e]">Reason *</label>
              <input value={cnReason} onChange={(e) => setCnReason(e.target.value)} placeholder="Scope reduction / additional filing fee" className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2.5" />
            </div>
            <div className="flex justify-end gap-2 pt-2">
              <button type="button" onClick={() => setCnInvoice(null)} className="rounded-lg border border-[#d6d3d1] px-3 py-1.5 font-medium cursor-pointer">Cancel</button>
              <button type="button" disabled={!cnReason.trim()} onClick={() => cnMutation.mutate()} className="rounded-lg bg-[#065f46] px-4 py-1.5 font-semibold text-white cursor-pointer">Raise Note</button>
            </div>
          </div>
        </div>
      )}

      {/* Write-Off / Cancel Modal */}
      {reasonModal && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4">
          <div className="w-full max-w-md rounded-xl border border-[#e7e5e4] bg-white p-5 shadow-xl space-y-3 text-xs">
            <h2 className="font-serif text-lg font-semibold text-[#1c1917]">
              {reasonModal.mode === 'write-off' ? 'Write Off Invoice' : 'Cancel Invoice'} — {reasonModal.inv.invoiceNumber}
            </h2>
            <div>
              <label className="block font-medium text-[#57534e]">Authorized Reason *</label>
              <input value={actionReason} onChange={(e) => setActionReason(e.target.value)} placeholder="Partner-approved bad debt write-off / billing error" className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2.5" />
            </div>
            <div className="flex justify-end gap-2 pt-2">
              <button type="button" onClick={() => setReasonModal(null)} className="rounded-lg border border-[#d6d3d1] px-3 py-1.5 font-medium cursor-pointer">Close</button>
              <button type="button" disabled={!actionReason.trim()} onClick={() => writeOffCancelMutation.mutate()} className="rounded-lg bg-rose-700 px-4 py-1.5 font-semibold text-white cursor-pointer">
                Confirm
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
};
