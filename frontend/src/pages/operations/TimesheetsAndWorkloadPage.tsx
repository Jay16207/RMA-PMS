import React, { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CheckCircle2, Plus, Send, Trash2, XCircle } from 'lucide-react';
import { apiClient, extractProblemMessage } from '@/api/client';
import { useAuth } from '@/contexts/AuthContext';
import { formatDateIN } from '@/lib/format';
import { cn } from '@/lib/utils';

interface TimesheetEntryRow {
  clientId: string;
  taskId?: string | null;
  workDate: string;
  hours: number;
  isBillable: boolean;
  description: string;
}

interface TimesheetItem {
  id: string;
  employeeUserId: string;
  employeeName: string;
  weekStartDate: string;
  weekEndDate: string;
  status: string;
  totalHours: number | string;
  billableHours: number | string;
  entries: { clientName: string; taskTitle?: string | null; workDate: string; hours: number | string; isBillable: boolean; description?: string | null }[];
}

export const TimesheetsPage: React.FC = () => {
  const { user, hasPermission } = useAuth();
  const qc = useQueryClient();
  const canApprove = hasPermission('Timesheets', 'Approve');

  const todayStr = new Date().toISOString().slice(0, 10);
  const [weekStart, setWeekStart] = useState(todayStr);
  const [rows, setRows] = useState<TimesheetEntryRow[]>([
    { clientId: '', workDate: todayStr, hours: 4, isBillable: true, description: 'Audit verification & working papers' },
  ]);
  const [banner, setBanner] = useState<string | null>(null);
  const [errorMsg, setErrorMsg] = useState<string | null>(null);

  const tsQuery = useQuery({
    queryKey: ['timesheets'],
    queryFn: async () => {
      const res = await fetch('/api/v1/timesheets', { credentials: 'include' });
      if (!res.ok) throw new Error('Failed to load timesheets');
      return (await res.json()) as TimesheetItem[];
    },
  });

  const clientsQuery = useQuery({
    queryKey: ['clients-mini-ts'],
    queryFn: async () => {
      const { data } = await apiClient.GET('/api/v1/clients', { params: { query: { page: 1, pageSize: 100 } } });
      return data?.data ?? [];
    },
  });

  const saveMutation = useMutation({
    mutationFn: async (submit: boolean) => {
      const fallbackClientId = clientsQuery.data?.[0]?.id ?? '';
      const cleaned = rows.map((r) => ({ ...r, clientId: r.clientId || fallbackClientId }));
      const res = await fetch('/api/v1/timesheets', {
        method: 'POST',
        credentials: 'include',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ weekStartDate: weekStart, submitForApproval: submit, entries: cleaned }),
      });
      if (!res.ok) throw new Error(extractProblemMessage(await res.json().catch(() => null)));
      return res.json();
    },
    onSuccess: (ts) => {
      setBanner(`Timesheet saved (${ts.status}) — ${ts.totalHours}h total.`);
      setErrorMsg(null);
      qc.invalidateQueries({ queryKey: ['timesheets'] });
    },
    onError: (e: Error) => setErrorMsg(e.message),
  });

  const reviewMutation = useMutation({
    mutationFn: async ({ id, approve }: { id: string; approve: boolean }) => {
      const res = await fetch(`/api/v1/timesheets/${id}/review`, {
        method: 'POST',
        credentials: 'include',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ approve, remarks: approve ? 'Approved' : 'Please revise time allocation' }),
      });
      if (!res.ok) throw new Error(extractProblemMessage(await res.json().catch(() => null)));
      return res.json();
    },
    onSuccess: () => {
      setBanner('Timesheet review status updated and synced with task actual hours.');
      qc.invalidateQueries({ queryKey: ['timesheets'] });
    },
    onError: (e: Error) => setErrorMsg(e.message),
  });

  return (
    <div className="space-y-6">
      <div>
        <h1 className="font-serif text-3xl font-semibold tracking-tight text-[#1c1917]">Timesheets &amp; Time Tracking</h1>
        <p className="mt-1 text-sm text-[#57534e]">Log weekly billable &amp; non-billable hours against clients/tasks with Manager/Partner approval.</p>
      </div>

      {banner && <div className="rounded-lg border border-emerald-200 bg-[#ecfdf5] px-4 py-2.5 text-xs font-medium text-[#065f46]">{banner}</div>}
      {errorMsg && <div className="rounded-lg border border-red-200 bg-red-50 px-4 py-2.5 text-xs font-medium text-red-700">{errorMsg}</div>}

      {/* Weekly Entry Builder */}
      <div className="rounded-xl border border-[#e7e5e4] bg-white p-5 space-y-3 text-xs">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div className="flex items-center gap-3">
            <h2 className="font-serif text-lg font-semibold text-[#1c1917]">Weekly Entry Grid</h2>
            <input type="date" value={weekStart} onChange={(e) => setWeekStart(e.target.value)} className="h-8 rounded-md border border-[#d6d3d1] px-2" />
          </div>
          <button
            type="button"
            onClick={() => setRows([...rows, { clientId: clientsQuery.data?.[0]?.id ?? '', workDate: weekStart, hours: 2, isBillable: true, description: '' }])}
            className="inline-flex items-center gap-1 font-semibold text-[#065f46] cursor-pointer"
          >
            <Plus className="h-3.5 w-3.5" /> Add Time Row
          </button>
        </div>

        <div className="space-y-2">
          {rows.map((r, i) => (
            <div key={i} className="grid grid-cols-12 gap-2 items-center rounded-lg border border-[#e7e5e4] bg-[#faf8f5] p-2">
              <select
                value={r.clientId || clientsQuery.data?.[0]?.id || ''}
                onChange={(e) => { const n = [...rows]; n[i].clientId = e.target.value; setRows(n); }}
                className="col-span-3 h-8 rounded border border-[#d6d3d1] bg-white px-2"
              >
                {(clientsQuery.data ?? []).map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
              </select>
              <input type="date" value={r.workDate} onChange={(e) => { const n = [...rows]; n[i].workDate = e.target.value; setRows(n); }} className="col-span-2 h-8 rounded border border-[#d6d3d1] bg-white px-2" />
              <input type="number" step="0.5" value={r.hours} onChange={(e) => { const n = [...rows]; n[i].hours = Number(e.target.value); setRows(n); }} className="col-span-1 h-8 rounded border border-[#d6d3d1] bg-white px-2 text-right font-mono" />
              <label className="col-span-2 flex items-center justify-center gap-1 font-medium cursor-pointer">
                <input type="checkbox" checked={r.isBillable} onChange={(e) => { const n = [...rows]; n[i].isBillable = e.target.checked; setRows(n); }} className="accent-[#065f46]" />
                Billable
              </label>
              <input value={r.description} onChange={(e) => { const n = [...rows]; n[i].description = e.target.value; setRows(n); }} placeholder="Work done..." className="col-span-3 h-8 rounded border border-[#d6d3d1] bg-white px-2" />
              <button type="button" onClick={() => rows.length > 1 && setRows(rows.filter((_, idx) => idx !== i))} className="col-span-1 flex justify-center text-[#78716c] hover:text-red-600 cursor-pointer">
                <Trash2 className="h-3.5 w-3.5" />
              </button>
            </div>
          ))}
        </div>

        <div className="flex justify-end gap-2 pt-1">
          <button type="button" onClick={() => saveMutation.mutate(false)} className="rounded-lg border border-[#065f46] px-3.5 py-1.5 font-semibold text-[#065f46] cursor-pointer">
            Save Draft
          </button>
          <button type="button" onClick={() => saveMutation.mutate(true)} className="inline-flex items-center gap-1.5 rounded-lg bg-[#065f46] px-4 py-1.5 font-semibold text-white cursor-pointer">
            <Send className="h-3.5 w-3.5" /> Submit for Approval
          </button>
        </div>
      </div>

      {/* Submitted Timesheets List */}
      <div className="overflow-x-auto rounded-xl border border-[#e7e5e4] bg-white">
        <table className="min-w-full divide-y divide-[#e7e5e4] text-left text-xs">
          <thead className="bg-[#faf8f5] text-[11px] uppercase tracking-wider text-[#78716c]">
            <tr>
              <th className="px-4 py-3">Employee</th>
              <th className="px-4 py-3">Week Starting</th>
              <th className="px-4 py-3">Status</th>
              <th className="px-4 py-3 text-right">Billable / Total</th>
              <th className="px-4 py-3">Breakdown</th>
              <th className="px-4 py-3 text-right">Approval</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-[#f5f5f4]">
            {(tsQuery.data ?? []).map((t) => {
              const isOwn = user?.id === t.employeeUserId;
              return (
                <tr key={t.id}>
                  <td className="px-4 py-3 font-medium text-[#1c1917]">{t.employeeName}</td>
                  <td className="px-4 py-3">{formatDateIN(t.weekStartDate)}</td>
                  <td className="px-4 py-3">
                    <span className={cn('rounded-full px-2 py-0.5 text-[11px] font-semibold', t.status === 'Approved' ? 'bg-emerald-50 text-emerald-700' : 'bg-amber-50 text-amber-800')}>
                      {t.status}
                    </span>
                  </td>
                  <td className="px-4 py-3 text-right font-mono font-semibold">{t.billableHours}h / {t.totalHours}h</td>
                  <td className="px-4 py-3 text-[11px] text-[#57534e]">
                    {t.entries.slice(0, 2).map((e, i) => <div key={i}>{e.clientName}: {e.hours}h</div>)}
                  </td>
                  <td className="px-4 py-3 text-right space-x-1.5">
                    {canApprove && t.status === 'Submitted' && (
                      <>
                        <button
                          type="button"
                          disabled={isOwn}
                          title={isOwn ? 'Maker-checker: cannot approve own timesheet' : 'Approve timesheet'}
                          onClick={() => reviewMutation.mutate({ id: t.id, approve: true })}
                          className="inline-flex items-center gap-1 rounded-md bg-[#065f46] px-2.5 py-1 text-[11px] font-semibold text-white disabled:opacity-40 cursor-pointer"
                        >
                          <CheckCircle2 className="h-3 w-3" /> Approve
                        </button>
                        <button
                          type="button"
                          disabled={isOwn}
                          onClick={() => reviewMutation.mutate({ id: t.id, approve: false })}
                          className="inline-flex items-center gap-1 rounded-md border border-red-200 px-2 py-1 text-[11px] font-semibold text-red-700 disabled:opacity-40 cursor-pointer"
                        >
                          <XCircle className="h-3 w-3" /> Reject
                        </button>
                      </>
                    )}
                  </td>
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>
    </div>
  );
};

export const WorkloadPage: React.FC = () => {
  const { data } = useQuery({
    queryKey: ['reports-workload'],
    queryFn: async () => {
      const res = await fetch('/api/v1/reports/workload', { credentials: 'include' });
      if (!res.ok) throw new Error('Failed to load workload');
      return (await res.json()) as {
        employeeUserId: string;
        employeeName: string;
        designation: string;
        employeeType: string;
        activeTaskCount: number;
        completedTaskCount: number;
        overdueTaskCount: number;
        reworkTaskCount: number;
        estimatedAssignedHours: number | string;
        loggedActualHours: number | string;
        weeklyCapacityHours: number | string;
        utilizationPercent: number | string;
      }[];
    },
  });

  return (
    <div className="space-y-6">
      <div>
        <h1 className="font-serif text-3xl font-semibold tracking-tight text-[#1c1917]">Team Workload &amp; Capacity Analytics</h1>
        <p className="mt-1 text-sm text-[#57534e]">
          Balanced view combining active tasks, overdue/rework indicators, and estimated assigned hours vs. weekly capacity.
        </p>
      </div>

      <div className="overflow-x-auto rounded-xl border border-[#e7e5e4] bg-white">
        <table className="min-w-full divide-y divide-[#e7e5e4] text-left text-xs">
          <thead className="bg-[#faf8f5] text-[11px] uppercase tracking-wider text-[#78716c]">
            <tr>
              <th className="px-4 py-3">Staff Member</th>
              <th className="px-4 py-3">Cadre</th>
              <th className="px-4 py-3 text-right">Active Tasks</th>
              <th className="px-4 py-3 text-right">Completed</th>
              <th className="px-4 py-3 text-right">Overdue / Rework</th>
              <th className="px-4 py-3 text-right">Est. Assigned / Capacity</th>
              <th className="px-4 py-3 text-right">Logged Actual</th>
              <th className="px-4 py-3 text-right">Utilization</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-[#f5f5f4]">
            {(data ?? []).map((w) => {
              const util = Number(w.utilizationPercent) || 0;
              return (
                <tr key={w.employeeUserId}>
                  <td className="px-4 py-3 font-medium text-[#1c1917]">
                    {w.employeeName}
                    <div className="text-[11px] text-[#78716c]">{w.designation}</div>
                  </td>
                  <td className="px-4 py-3">{w.employeeType}</td>
                  <td className="px-4 py-3 text-right font-mono font-semibold">{w.activeTaskCount}</td>
                  <td className="px-4 py-3 text-right font-mono text-[#065f46]">{w.completedTaskCount}</td>
                  <td className="px-4 py-3 text-right font-mono text-red-700">{w.overdueTaskCount} / {w.reworkTaskCount}</td>
                  <td className="px-4 py-3 text-right font-mono">{w.estimatedAssignedHours}h / {w.weeklyCapacityHours}h</td>
                  <td className="px-4 py-3 text-right font-mono">{w.loggedActualHours}h</td>
                  <td className="px-4 py-3 text-right">
                    <span className={cn('rounded-full px-2 py-0.5 font-mono text-[11px] font-semibold', util > 100 ? 'bg-red-50 text-red-700' : 'bg-emerald-50 text-emerald-700')}>
                      {util}%
                    </span>
                  </td>
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>
    </div>
  );
};
