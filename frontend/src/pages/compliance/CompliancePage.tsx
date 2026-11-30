import React, { useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  CalendarClock, CheckCircle2, FileCheck2, Filter, Plus, RefreshCw, ShieldAlert,
} from 'lucide-react';
import { apiClient, apiFetch, extractProblemMessage } from '@/api/client';
import { useAuth } from '@/contexts/AuthContext';
import { formatDateIN, formatINR } from '@/lib/format';
import { cn } from '@/lib/utils';

type ComplianceTab = 'filings' | 'rules' | 'applicability';

interface ComplianceRevision {
  id: string;
  financialYear: string;
  compliancePeriod: string;
  originalDueDate: string;
  revisedDueDate: string;
  circularReference: string;
  circularDate?: string | null;
  reason?: string | null;
  createdAt: string;
}

interface ComplianceRule {
  id: string;
  code: string;
  title: string;
  complianceType: string;
  frequency: string;
  baseDueDay: number;
  actSection?: string | null;
  description?: string | null;
  isActive: boolean;
  revisions: ComplianceRevision[];
}

interface FilingRecord {
  id: string;
  clientId: string;
  clientName: string;
  complianceRuleId: string;
  ruleCode: string;
  ruleTitle: string;
  complianceType: string;
  financialYear: string;
  compliancePeriod: string;
  dueDate: string;
  status: string;
  acknowledgementNo?: string | null;
  challanNo?: string | null;
  filedDate?: string | null;
  taxPaidAmount: number | string;
  lateFeeAmount: number | string;
  remarks?: string | null;
}

interface ApplicabilityRow {
  clientId: string;
  clientName: string;
  complianceRuleId: string;
  ruleCode: string;
  ruleTitle: string;
  isApplicable: boolean;
  exclusionReason?: string | null;
}

const COMPLIANCE_TYPES = ['', 'GST', 'IncomeTax', 'TDS', 'ROC_MCA', 'Audit'] as const;

export const CompliancePage: React.FC = () => {
  const { hasPermission, selectedFy } = useAuth();
  const qc = useQueryClient();
  const canEdit = hasPermission('Compliance', 'Edit');
  const canCreate = hasPermission('Compliance', 'Create');

  const [tab, setTab] = useState<ComplianceTab>('filings');
  const [typeFilter, setTypeFilter] = useState<string>('');
  const [statusFilter, setStatusFilter] = useState<string>('');
  const [banner, setBanner] = useState<string | null>(null);
  const [errorMsg, setErrorMsg] = useState<string | null>(null);

  // Extension modal
  const [extendRule, setExtendRule] = useState<ComplianceRule | null>(null);
  const [extPeriod, setExtPeriod] = useState('Nov 2026');
  const [extOrigDate, setExtOrigDate] = useState('2026-12-20');
  const [extNewDate, setExtNewDate] = useState('2026-12-31');
  const [extCircular, setExtCircular] = useState('');
  const [extReason, setExtReason] = useState('');

  // Ack modal
  const [ackFiling, setAckFiling] = useState<FilingRecord | null>(null);
  const [ackNo, setAckNo] = useState('');
  const [challanNo, setChallanNo] = useState('');
  const [taxPaid, setTaxPaid] = useState('0');
  const [ackRemarks, setAckRemarks] = useState('');

  // Create filing modal
  const [newFilingOpen, setNewFilingOpen] = useState(false);
  const [nfClientId, setNfClientId] = useState('');
  const [nfRuleId, setNfRuleId] = useState('');
  const [nfPeriod, setNfPeriod] = useState('Nov 2026');
  const [nfDueDate, setNfDueDate] = useState('2026-12-20');

  // Client Applicability modal
  const [appOpen, setAppOpen] = useState(false);
  const [appClientId, setAppClientId] = useState('');
  const [appRuleId, setAppRuleId] = useState('');
  const [appApplicable, setAppApplicable] = useState(true);
  const [appReason, setAppReason] = useState('');

  const rulesQuery = useQuery({
    queryKey: ['compliance-rules', typeFilter],
    queryFn: async () => {
      const qs = typeFilter ? `?type=${encodeURIComponent(typeFilter)}` : '';
      const res = await apiFetch(`/api/v1/compliance/rules${qs}`);
      if (!res.ok) throw new Error('Failed to load compliance rules');
      return (await res.json()) as ComplianceRule[];
    },
  });

  const filingsQuery = useQuery({
    queryKey: ['compliance-filings', typeFilter, statusFilter, selectedFy],
    queryFn: async () => {
      const params = new URLSearchParams();
      if (typeFilter) params.set('type', typeFilter);
      if (statusFilter) params.set('status', statusFilter);
      if (selectedFy) params.set('financialYear', selectedFy);
      const res = await apiFetch(`/api/v1/compliance/filings?${params.toString()}`);
      if (!res.ok) throw new Error('Failed to load filings');
      return (await res.json()) as FilingRecord[];
    },
  });

  const appQuery = useQuery({
    queryKey: ['compliance-applicability'],
    queryFn: async () => {
      const res = await apiFetch('/api/v1/compliance/applicability');
      if (!res.ok) throw new Error('Failed to load applicability');
      return (await res.json()) as ApplicabilityRow[];
    },
  });

  const clientsQuery = useQuery({
    queryKey: ['clients-mini-compliance'],
    queryFn: async () => {
      const { data } = await apiClient.GET('/api/v1/clients', { params: { query: { page: 1, pageSize: 100 } } });
      return data?.data ?? [];
    },
  });

  const extendMutation = useMutation({
    mutationFn: async () => {
      if (!extendRule) throw new Error('No rule selected');
      const res = await apiFetch(`/api/v1/compliance/rules/${extendRule.id}/extend`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          financialYear: selectedFy,
          compliancePeriod: extPeriod,
          originalDueDate: extOrigDate,
          revisedDueDate: extNewDate,
          circularReference: extCircular,
          reason: extReason,
          propagateToOpenFilingsAndTasks: true,
        }),
      });
      if (!res.ok) throw new Error(extractProblemMessage(await res.json().catch(() => null)));
      return res.json();
    },
    onSuccess: () => {
      setBanner(`Due-date extension circular recorded for ${extendRule?.code} and propagated to open filings.`);
      setErrorMsg(null);
      setExtendRule(null);
      qc.invalidateQueries({ queryKey: ['compliance-rules'] });
      qc.invalidateQueries({ queryKey: ['compliance-filings'] });
    },
    onError: (e: Error) => setErrorMsg(e.message),
  });

  const ackMutation = useMutation({
    mutationFn: async () => {
      if (!ackFiling) throw new Error('No filing selected');
      const res = await apiFetch(`/api/v1/compliance/filings/${ackFiling.id}/acknowledgement`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          status: 'Filed',
          acknowledgementNo: ackNo,
          challanNo: challanNo || null,
          filedDate: new Date().toISOString(),
          taxPaidAmount: Number(taxPaid) || 0,
          lateFeeAmount: 0,
          remarks: ackRemarks || null,
        }),
      });
      if (!res.ok) throw new Error(extractProblemMessage(await res.json().catch(() => null)));
      return res.json();
    },
    onSuccess: () => {
      setBanner(`Filing acknowledgement ${ackNo} recorded for ${ackFiling?.clientName}.`);
      setErrorMsg(null);
      setAckFiling(null);
      setAckNo('');
      setChallanNo('');
      qc.invalidateQueries({ queryKey: ['compliance-filings'] });
    },
    onError: (e: Error) => setErrorMsg(e.message),
  });

  const setAppMutation = useMutation({
    mutationFn: async () => {
      const res = await apiFetch('/api/v1/compliance/applicability', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          clientId: appClientId,
          complianceRuleId: appRuleId,
          isApplicable: appApplicable,
          exclusionReason: appReason || null,
        }),
      });
      if (!res.ok) throw new Error(extractProblemMessage(await res.json().catch(() => null)));
      return res.json();
    },
    onSuccess: () => {
      setBanner('Client compliance applicability override saved.');
      setAppOpen(false);
      setAppReason('');
      qc.invalidateQueries({ queryKey: ['compliance-applicability'] });
    },
    onError: (e: Error) => setErrorMsg(e.message),
  });

  const createFilingMutation = useMutation({
    mutationFn: async () => {
      const res = await apiFetch('/api/v1/compliance/filings', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          clientId: nfClientId,
          complianceRuleId: nfRuleId,
          financialYear: selectedFy,
          compliancePeriod: nfPeriod,
          dueDate: nfDueDate,
        }),
      });
      if (!res.ok) throw new Error(extractProblemMessage(await res.json().catch(() => null)));
      return res.json();
    },
    onSuccess: () => {
      setBanner('Scheduled new compliance filing entry.');
      setNewFilingOpen(false);
      qc.invalidateQueries({ queryKey: ['compliance-filings'] });
    },
    onError: (e: Error) => setErrorMsg(e.message),
  });

  const filingStats = useMemo(() => {
    const list = filingsQuery.data ?? [];
    return {
      total: list.length,
      pending: list.filter((f) => f.status === 'Pending' || f.status === 'InProgress').length,
      extended: list.filter((f) => f.status === 'Extended').length,
      filed: list.filter((f) => f.status === 'Filed').length,
    };
  }, [filingsQuery.data]);

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <h1 className="font-serif text-3xl font-semibold tracking-tight text-[#1c1917]">
            Indian Statutory Compliance Calendar
          </h1>
          <p className="mt-1 text-sm text-[#57534e]">
            Versioned GST, Income Tax, Tax Audit, TDS &amp; ROC rules with CBDT/CBIC/MCA extension circulars (never hardcoded).
          </p>
        </div>
        {canCreate && (
          <button
            type="button"
            onClick={() => {
              setNfClientId(clientsQuery.data?.[0]?.id ?? '');
              setNfRuleId(rulesQuery.data?.[0]?.id ?? '');
              setNewFilingOpen(true);
            }}
            className="inline-flex items-center gap-2 rounded-lg bg-[#065f46] px-4 py-2 text-xs font-semibold text-white shadow-xs hover:bg-[#064e3b] cursor-pointer"
          >
            <Plus className="h-3.5 w-3.5" />
            Schedule Filing
          </button>
        )}
      </div>

      {banner && (
        <div className="rounded-lg border border-emerald-200 bg-[#ecfdf5] px-4 py-2.5 text-xs font-medium text-[#065f46]">
          {banner}
        </div>
      )}
      {errorMsg && (
        <div className="rounded-lg border border-red-200 bg-red-50 px-4 py-2.5 text-xs font-medium text-red-700">
          {errorMsg}
        </div>
      )}

      {/* KPI Strip */}
      <div className="grid grid-cols-2 gap-4 lg:grid-cols-4">
        <div className="rounded-xl border border-[#e7e5e4] bg-white p-4">
          <div className="text-[11px] font-semibold uppercase tracking-wider text-[#78716c]">Scheduled Returns</div>
          <div className="mt-1 font-mono text-2xl font-bold tabular-nums text-[#1c1917]">{filingStats.total}</div>
        </div>
        <div className="rounded-xl border border-[#e7e5e4] bg-white p-4">
          <div className="text-[11px] font-semibold uppercase tracking-wider text-[#78716c]">Open / In Progress</div>
          <div className="mt-1 font-mono text-2xl font-bold tabular-nums text-amber-700">{filingStats.pending}</div>
        </div>
        <div className="rounded-xl border border-[#e7e5e4] bg-white p-4">
          <div className="text-[11px] font-semibold uppercase tracking-wider text-[#78716c]">Circular Extended</div>
          <div className="mt-1 font-mono text-2xl font-bold tabular-nums text-blue-700">{filingStats.extended}</div>
        </div>
        <div className="rounded-xl border border-[#e7e5e4] bg-white p-4">
          <div className="text-[11px] font-semibold uppercase tracking-wider text-[#78716c]">Filed &amp; Acknowledged</div>
          <div className="mt-1 font-mono text-2xl font-bold tabular-nums text-[#065f46]">{filingStats.filed}</div>
        </div>
      </div>

      {/* Tabs + Filters */}
      <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-[#e7e5e4] bg-white p-3">
        <div className="flex items-center gap-1">
          {(
            [
              ['filings', 'Compliance Calendar & Filings'],
              ['rules', 'Rules & Extension Circulars'],
              ['applicability', 'Client Applicability Matrix'],
            ] as const
          ).map(([k, lbl]) => (
            <button
              key={k}
              type="button"
              onClick={() => setTab(k)}
              className={cn(
                'rounded-lg px-3 py-1.5 text-xs font-semibold transition-colors cursor-pointer',
                tab === k ? 'bg-[#065f46] text-white' : 'text-[#57534e] hover:bg-[#faf8f5]',
              )}
            >
              {lbl}
            </button>
          ))}
        </div>

        <div className="flex items-center gap-2">
          <Filter className="h-3.5 w-3.5 text-[#78716c]" />
          <select
            value={typeFilter}
            onChange={(e) => setTypeFilter(e.target.value)}
            className="h-8 rounded-md border border-[#d6d3d1] bg-white px-2 text-xs text-[#1c1917]"
          >
            {COMPLIANCE_TYPES.map((t) => (
              <option key={t || 'all'} value={t}>
                {t || 'All Statutory Acts'}
              </option>
            ))}
          </select>
          {tab === 'filings' && (
            <select
              value={statusFilter}
              onChange={(e) => setStatusFilter(e.target.value)}
              className="h-8 rounded-md border border-[#d6d3d1] bg-white px-2 text-xs text-[#1c1917]"
            >
              <option value="">All Statuses</option>
              <option value="Pending">Pending</option>
              <option value="InProgress">In Progress</option>
              <option value="Extended">Extended</option>
              <option value="Filed">Filed</option>
            </select>
          )}
        </div>
      </div>

      {/* Tab Content */}
      {tab === 'filings' && (
        <div className="overflow-x-auto rounded-xl border border-[#e7e5e4] bg-white">
          <table className="min-w-full divide-y divide-[#e7e5e4] text-left text-xs">
            <thead className="bg-[#faf8f5] text-[11px] font-semibold uppercase tracking-wider text-[#78716c]">
              <tr>
                <th className="px-4 py-3">Client</th>
                <th className="px-4 py-3">Compliance Return</th>
                <th className="px-4 py-3">Period</th>
                <th className="px-4 py-3">Due Date</th>
                <th className="px-4 py-3">Status</th>
                <th className="px-4 py-3">ARN / Acknowledgement</th>
                <th className="px-4 py-3 text-right">Tax Paid</th>
                <th className="px-4 py-3 text-right">Action</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-[#f5f5f4]">
              {(filingsQuery.data ?? []).map((f) => (
                <tr key={f.id} className="hover:bg-[#faf8f5]/70">
                  <td className="px-4 py-3 font-medium text-[#1c1917]">{f.clientName}</td>
                  <td className="px-4 py-3">
                    <span className="font-semibold text-[#065f46]">{f.ruleCode}</span>
                    <div className="text-[11px] text-[#78716c]">{f.ruleTitle}</div>
                  </td>
                  <td className="px-4 py-3 text-[#57534e]">{f.compliancePeriod}</td>
                  <td className="px-4 py-3 font-mono text-[#1c1917]">{formatDateIN(f.dueDate)}</td>
                  <td className="px-4 py-3">
                    <span
                      className={cn(
                        'inline-flex rounded-full px-2 py-0.5 text-[11px] font-semibold',
                        f.status === 'Filed'
                          ? 'bg-emerald-50 text-emerald-700'
                          : f.status === 'Extended'
                            ? 'bg-blue-50 text-blue-700'
                            : 'bg-amber-50 text-amber-800',
                      )}
                    >
                      {f.status}
                    </span>
                  </td>
                  <td className="px-4 py-3 font-mono text-[11px] text-[#57534e]">
                    {f.acknowledgementNo ? `${f.acknowledgementNo} (${formatDateIN(f.filedDate)})` : '—'}
                  </td>
                  <td className="px-4 py-3 text-right font-mono tabular-nums text-[#1c1917]">
                    {formatINR(f.taxPaidAmount)}
                  </td>
                  <td className="px-4 py-3 text-right">
                    {f.status !== 'Filed' && canEdit && (
                      <button
                        type="button"
                        onClick={() => {
                          setAckFiling(f);
                          setAckNo('');
                          setChallanNo('');
                          setTaxPaid('0');
                        }}
                        className="inline-flex items-center gap-1 rounded-md border border-[#065f46]/30 bg-[#ecfdf5] px-2.5 py-1 text-[11px] font-semibold text-[#065f46] hover:bg-[#d1fae5] cursor-pointer"
                      >
                        <FileCheck2 className="h-3 w-3" />
                        Record ARN
                      </button>
                    )}
                    {f.status === 'Filed' && (
                      <span className="inline-flex items-center gap-1 text-[11px] font-medium text-[#065f46]">
                        <CheckCircle2 className="h-3.5 w-3.5" /> Filed
                      </span>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      {tab === 'rules' && (
        <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
          {(rulesQuery.data ?? []).map((r) => (
            <div key={r.id} className="rounded-xl border border-[#e7e5e4] bg-white p-4 space-y-3">
              <div className="flex items-start justify-between gap-2">
                <div>
                  <div className="flex items-center gap-2">
                    <span className="rounded-md bg-[#ecfdf5] px-2 py-0.5 font-mono text-xs font-bold text-[#065f46]">
                      {r.code}
                    </span>
                    <span className="text-[11px] font-medium text-[#78716c]">
                      {r.complianceType} • {r.frequency} • Day {r.baseDueDay}
                    </span>
                  </div>
                  <h3 className="mt-1 font-serif text-base font-semibold text-[#1c1917]">{r.title}</h3>
                  {r.actSection && <p className="text-[11px] text-[#78716c]">{r.actSection}</p>}
                </div>
                {canEdit && (
                  <button
                    type="button"
                    onClick={() => {
                      setExtendRule(r);
                      setExtCircular('');
                      setExtReason('');
                    }}
                    className="inline-flex items-center gap-1 rounded-md border border-[#d6d3d1] px-2.5 py-1 text-[11px] font-semibold text-[#1c1917] hover:bg-[#faf8f5] cursor-pointer shrink-0"
                  >
                    <CalendarClock className="h-3 w-3 text-[#065f46]" />
                    Extend Due Date
                  </button>
                )}
              </div>

              {r.revisions.length > 0 && (
                <div className="rounded-lg border border-blue-200 bg-blue-50/60 p-2.5 space-y-1">
                  <div className="flex items-center gap-1 text-[11px] font-semibold text-blue-800">
                    <RefreshCw className="h-3 w-3" /> Extension Circular History
                  </div>
                  {r.revisions.map((rev) => (
                    <div key={rev.id} className="text-[11px] text-blue-900">
                      <strong>{rev.circularReference}</strong>: {rev.compliancePeriod} extended{' '}
                      <span className="font-mono">{formatDateIN(rev.originalDueDate)}</span> →{' '}
                      <span className="font-mono font-semibold">{formatDateIN(rev.revisedDueDate)}</span>
                    </div>
                  ))}
                </div>
              )}
            </div>
          ))}
        </div>
      )}

      {tab === 'applicability' && (
        <div className="rounded-xl border border-[#e7e5e4] bg-white p-4 space-y-3">
          <div className="flex flex-wrap items-center justify-between gap-2 text-xs text-[#57534e]">
            <div className="flex items-center gap-2">
              <ShieldAlert className="h-4 w-4 text-[#065f46]" />
              Client-specific inclusions/exclusions override firm defaults for automated calendar generation.
            </div>
            {canEdit && (
              <button
                type="button"
                onClick={() => {
                  setAppClientId(clientsQuery.data?.[0]?.id ?? '');
                  setAppRuleId(rulesQuery.data?.[0]?.id ?? '');
                  setAppOpen(true);
                }}
                className="inline-flex items-center gap-1 rounded-lg bg-[#065f46] px-3 py-1.5 font-semibold text-white cursor-pointer"
              >
                <Plus className="h-3.5 w-3.5" /> Set Rule Applicability
              </button>
            )}
          </div>
          {(appQuery.data ?? []).length === 0 ? (
            <p className="py-6 text-center text-xs text-[#78716c]">
              All active clients currently follow default statutory rule applicability. Overrides will appear here.
            </p>
          ) : (
            <table className="min-w-full divide-y divide-[#e7e5e4] text-left text-xs">
              <thead className="bg-[#faf8f5] text-[11px] uppercase text-[#78716c]">
                <tr>
                  <th className="px-3 py-2">Client</th>
                  <th className="px-3 py-2">Rule</th>
                  <th className="px-3 py-2">Applicable</th>
                  <th className="px-3 py-2">Reason</th>
                </tr>
              </thead>
              <tbody>
                {(appQuery.data ?? []).map((a) => (
                  <tr key={`${a.clientId}-${a.complianceRuleId}`} className="border-b border-[#f5f5f4]">
                    <td className="px-3 py-2 font-medium">{a.clientName}</td>
                    <td className="px-3 py-2">{a.ruleCode} — {a.ruleTitle}</td>
                    <td className="px-3 py-2">{a.isApplicable ? 'Applicable' : 'Excluded'}</td>
                    <td className="px-3 py-2 text-[#78716c]">{a.exclusionReason || '—'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </div>
      )}

      {/* Client Applicability Modal */}
      {appOpen && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4">
          <div className="w-full max-w-md rounded-xl border border-[#e7e5e4] bg-white p-5 shadow-xl space-y-3 text-xs">
            <h2 className="font-serif text-lg font-semibold text-[#1c1917]">Set Client Compliance Applicability</h2>
            <div>
              <label className="block font-medium text-[#57534e]">Client</label>
              <select value={appClientId} onChange={(e) => setAppClientId(e.target.value)} className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2">
                {(clientsQuery.data ?? []).map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
              </select>
            </div>
            <div>
              <label className="block font-medium text-[#57534e]">Statutory Rule</label>
              <select value={appRuleId} onChange={(e) => setAppRuleId(e.target.value)} className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2">
                {(rulesQuery.data ?? []).map((r) => <option key={r.id} value={r.id}>{r.code} — {r.title}</option>)}
              </select>
            </div>
            <label className="flex items-center gap-2 font-medium text-[#1c1917] cursor-pointer">
              <input type="checkbox" checked={appApplicable} onChange={(e) => setAppApplicable(e.target.checked)} className="accent-[#065f46]" />
              Applicable to this client
            </label>
            <div>
              <label className="block font-medium text-[#57534e]">Exclusion / Applicability Note</label>
              <input value={appReason} onChange={(e) => setAppReason(e.target.value)} placeholder="e.g. Exempt below GST composition threshold" className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2.5" />
            </div>
            <div className="flex justify-end gap-2 pt-2">
              <button type="button" onClick={() => setAppOpen(false)} className="rounded-lg border border-[#d6d3d1] px-3 py-1.5 font-medium cursor-pointer">Cancel</button>
              <button type="button" onClick={() => setAppMutation.mutate()} className="rounded-lg bg-[#065f46] px-4 py-1.5 font-semibold text-white cursor-pointer">Save Override</button>
            </div>
          </div>
        </div>
      )}

      {/* Extension Modal */}
      {extendRule && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4">
          <div className="w-full max-w-md rounded-xl border border-[#e7e5e4] bg-white p-5 shadow-xl space-y-3">
            <h2 className="font-serif text-lg font-semibold text-[#1c1917]">
              Record Statutory Extension — {extendRule.code}
            </h2>
            <div className="grid grid-cols-2 gap-3 text-xs">
              <div>
                <label className="block font-medium text-[#57534e]">Period</label>
                <input value={extPeriod} onChange={(e) => setExtPeriod(e.target.value)} className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2.5" />
              </div>
              <div>
                <label className="block font-medium text-[#57534e]">Circular Ref *</label>
                <input value={extCircular} onChange={(e) => setExtCircular(e.target.value)} placeholder="CBDT / CBIC Circular No." className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2.5" />
              </div>
              <div>
                <label className="block font-medium text-[#57534e]">Original Due Date</label>
                <input type="date" value={extOrigDate} onChange={(e) => setExtOrigDate(e.target.value)} className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2.5" />
              </div>
              <div>
                <label className="block font-medium text-[#57534e]">Revised Due Date *</label>
                <input type="date" value={extNewDate} onChange={(e) => setExtNewDate(e.target.value)} className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2.5" />
              </div>
            </div>
            <div className="text-xs">
              <label className="block font-medium text-[#57534e]">Notes / Reason</label>
              <input value={extReason} onChange={(e) => setExtReason(e.target.value)} className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2.5" />
            </div>
            <div className="flex justify-end gap-2 pt-2">
              <button type="button" onClick={() => setExtendRule(null)} className="rounded-lg border border-[#d6d3d1] px-3 py-1.5 text-xs font-medium cursor-pointer">
                Cancel
              </button>
              <button
                type="button"
                disabled={!extCircular.trim() || extendMutation.isPending}
                onClick={() => extendMutation.mutate()}
                className="rounded-lg bg-[#065f46] px-4 py-1.5 text-xs font-semibold text-white disabled:opacity-50 cursor-pointer"
              >
                Propagate Extension
              </button>
            </div>
          </div>
        </div>
      )}

      {/* Acknowledgement Modal */}
      {ackFiling && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4">
          <div className="w-full max-w-md rounded-xl border border-[#e7e5e4] bg-white p-5 shadow-xl space-y-3">
            <h2 className="font-serif text-lg font-semibold text-[#1c1917]">
              Record Filing Acknowledgement — {ackFiling.ruleCode}
            </h2>
            <p className="text-xs text-[#57534e]">{ackFiling.clientName} • {ackFiling.compliancePeriod}</p>
            <div className="space-y-2.5 text-xs">
              <div>
                <label className="block font-medium text-[#57534e]">ARN / Acknowledgement Number *</label>
                <input value={ackNo} onChange={(e) => setAckNo(e.target.value)} placeholder="e.g. AA2411260098412" className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2.5 font-mono" />
              </div>
              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label className="block font-medium text-[#57534e]">Challan / BSR No.</label>
                  <input value={challanNo} onChange={(e) => setChallanNo(e.target.value)} className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2.5 font-mono" />
                </div>
                <div>
                  <label className="block font-medium text-[#57534e]">Tax Paid (INR ₹)</label>
                  <input type="number" value={taxPaid} onChange={(e) => setTaxPaid(e.target.value)} className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2.5 font-mono" />
                </div>
              </div>
              <div>
                <label className="block font-medium text-[#57534e]">Remarks</label>
                <input value={ackRemarks} onChange={(e) => setAckRemarks(e.target.value)} className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2.5" />
              </div>
            </div>
            <div className="flex justify-end gap-2 pt-2">
              <button type="button" onClick={() => setAckFiling(null)} className="rounded-lg border border-[#d6d3d1] px-3 py-1.5 text-xs font-medium cursor-pointer">
                Cancel
              </button>
              <button
                type="button"
                disabled={!ackNo.trim() || ackMutation.isPending}
                onClick={() => ackMutation.mutate()}
                className="rounded-lg bg-[#065f46] px-4 py-1.5 text-xs font-semibold text-white disabled:opacity-50 cursor-pointer"
              >
                Save Acknowledgement
              </button>
            </div>
          </div>
        </div>
      )}

      {/* Create Filing Modal */}
      {newFilingOpen && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4">
          <div className="w-full max-w-md rounded-xl border border-[#e7e5e4] bg-white p-5 shadow-xl space-y-3 text-xs">
            <h2 className="font-serif text-lg font-semibold text-[#1c1917]">Schedule Compliance Return</h2>
            <div>
              <label className="block font-medium text-[#57534e]">Client</label>
              <select value={nfClientId} onChange={(e) => setNfClientId(e.target.value)} className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2">
                {(clientsQuery.data ?? []).map((c) => (
                  <option key={c.id} value={c.id}>{c.name}</option>
                ))}
              </select>
            </div>
            <div>
              <label className="block font-medium text-[#57534e]">Statutory Rule</label>
              <select value={nfRuleId} onChange={(e) => setNfRuleId(e.target.value)} className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2">
                {(rulesQuery.data ?? []).map((r) => (
                  <option key={r.id} value={r.id}>{r.code} — {r.title}</option>
                ))}
              </select>
            </div>
            <div className="grid grid-cols-2 gap-3">
              <div>
                <label className="block font-medium text-[#57534e]">Period</label>
                <input value={nfPeriod} onChange={(e) => setNfPeriod(e.target.value)} className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2.5" />
              </div>
              <div>
                <label className="block font-medium text-[#57534e]">Due Date</label>
                <input type="date" value={nfDueDate} onChange={(e) => setNfDueDate(e.target.value)} className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2.5" />
              </div>
            </div>
            <div className="flex justify-end gap-2 pt-2">
              <button type="button" onClick={() => setNewFilingOpen(false)} className="rounded-lg border border-[#d6d3d1] px-3 py-1.5 font-medium cursor-pointer">
                Cancel
              </button>
              <button
                type="button"
                onClick={() => createFilingMutation.mutate()}
                className="rounded-lg bg-[#065f46] px-4 py-1.5 font-semibold text-white cursor-pointer"
              >
                Create Schedule
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
};
