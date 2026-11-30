import React, { Suspense, lazy, useMemo, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertTriangle, ArrowRight, Building2, CheckCircle2, ClipboardList,
  Clock, Download, FileSpreadsheet, IndianRupee, Layers, Lock,
  RefreshCcw, Sparkles, UserCheck,
} from 'lucide-react';
import { apiClient, downloadFile, extractProblemMessage } from '@/api/client';
import type { components } from '@/api/schema';
import { useAuth } from '@/contexts/AuthContext';
import { formatDateIN, formatFinancialYear, formatINR } from '@/lib/format';
import { PageHeader } from '@/components/common/PageHeader';
import { StatusBadge } from '@/components/common/StatusBadge';
import { AssignWorkModal } from '@/components/tasks/AssignWorkModal';
import { AlertBanner, Button, Card, Input, Label, Select } from '@/components/ui/primitives';

const FinanceDashboardView = lazy(() =>
  import('@/pages/billing/FeesAndFinancePage').then((m) => ({ default: m.FinanceDashboardPage })),
);

type TaskRow = components['schemas']['TaskListItemDto'];
type TaskStatus = components['schemas']['TaskStatusEnum'];

export const DashboardPage: React.FC = () => {
  const { user, selectedFy, hasPermission, hasAnyRole } = useAuth();
  const isPrincipalDesk = hasAnyRole('Partner', 'SuperAdmin', 'Manager');

  if (isPrincipalDesk) {
    return <PrincipalsDeskView user={user} selectedFy={selectedFy} hasPermission={hasPermission} />;
  }
  if (!hasPermission('Tasks', 'View') && hasPermission('Invoices', 'View')) {
    return (
      <Suspense fallback={<div className="py-10 text-center text-xs text-[#57534e]">Loading finance desk...</div>}>
        <FinanceDashboardView />
      </Suspense>
    );
  }
  return <LimitedEmployeeDeskView user={user} selectedFy={selectedFy} hasPermission={hasPermission} />;
};

/* ═══════════════════════════════════════════════════════════════════════════
   OPTION 2A — PRINCIPAL'S DESK (Partner / SuperAdmin / Manager)
   ═══════════════════════════════════════════════════════════════════════════ */

const PrincipalsDeskView: React.FC<{
  user: ReturnType<typeof useAuth>['user'];
  selectedFy: string;
  hasPermission: ReturnType<typeof useAuth>['hasPermission'];
}> = ({ user, selectedFy, hasPermission }) => {
  const navigate = useNavigate();
  const queryClient = useQueryClient();

  // Assign Work 3-step Modal state
  const [assignModalOpen, setAssignModalOpen] = useState(false);
  const [assignFeedback, setAssignFeedback] = useState<string | null>(null);

  // Flexible Billing state
  const [activeBillTask, setActiveBillTask] = useState<TaskRow | null>(null);
  const [billClientId, setBillClientId] = useState('');
  const [billToName, setBillToName] = useState('');
  const [billDesc, setBillDesc] = useState('');
  const [billFee, setBillFee] = useState('15000');
  const [billInterState, setBillInterState] = useState(false);
  const [billDelegateId, setBillDelegateId] = useState('');
  const [billMsg, setBillMsg] = useState<string | null>(null);

  // Collection Radar state
  const [selectedRadarIds, setSelectedRadarIds] = useState<string[]>([]);
  const [followUpItemId, setFollowUpItemId] = useState<string | null>(null);
  const [followUpRemark, setFollowUpRemark] = useState('');
  const [followUpDate, setFollowUpDate] = useState('');

  // Queries
  const { data: clientsRes } = useQuery({
    queryKey: ['clients', 'desk'],
    queryFn: async () => (await apiClient.GET('/api/v1/clients', { params: { query: { page: 1, pageSize: 200 } } })).data,
    enabled: hasPermission('Clients', 'View'),
  });

  const { data: employeesRes } = useQuery({
    queryKey: ['employees', 'desk'],
    queryFn: async () => (await apiClient.GET('/api/v1/employees', { params: { query: { page: 1, pageSize: 200 } } })).data,
    enabled: hasPermission('Employees', 'View'),
  });

  const { data: approvalTasksRes } = useQuery({
    queryKey: ['tasks', 'desk-approvals', selectedFy],
    queryFn: async () =>
      (await apiClient.GET('/api/v1/tasks', { params: { query: { page: 1, pageSize: 50, financialYear: selectedFy } } })).data,
    enabled: hasPermission('Tasks', 'View'),
  });

  const { data: billingInstructions } = useQuery({
    queryKey: ['desk', 'billing-instructions'],
    queryFn: async () => (await apiClient.GET('/api/v1/desk/billing-instructions')).data ?? [],
    enabled: hasPermission('Invoices', 'View'),
  });

  const { data: collectionsRadar } = useQuery({
    queryKey: ['desk', 'collections-radar'],
    queryFn: async () => (await apiClient.GET('/api/v1/desk/collections-radar')).data ?? [],
    enabled: hasPermission('Receipts', 'View'),
  });

  const clients = useMemo(() => clientsRes?.data ?? [], [clientsRes]);
  const employees = useMemo(() => employeesRes?.data ?? [], [employeesRes]);
  const allTasks = useMemo(() => approvalTasksRes?.data ?? [], [approvalTasksRes]);

  const approvalQueue = useMemo(
    () =>
      allTasks.filter(
        (t) =>
          t.status === 'UnderReview' ||
          t.status === 'Approved' ||
          t.status === 'ReadyForFiling' ||
          t.status === 'FiledDelivered',
      ),
    [allTasks],
  );

  const totalRadarOutstanding = useMemo(
    () => (collectionsRadar ?? []).reduce((sum, x) => sum + Number(x.outstandingAmount || 0), 0),
    [collectionsRadar],
  );

  const totalQueuedBilling = useMemo(
    () => (billingInstructions ?? []).reduce((sum, b) => sum + Number(b.totalWithTax || 0), 0),
    [billingInstructions],
  );

  // Mutations
  const taskStatusMutation = useMutation({
    mutationFn: async ({ id, newStatus }: { id: string; newStatus: TaskStatus }) => {
      const { error } = await apiClient.PUT('/api/v1/tasks/{id}/status', {
        params: { path: { id } },
        body: { newStatus },
      });
      if (error) throw error;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['tasks'] });
    },
  });

  const createBillingMutation = useMutation({
    mutationFn: async () => {
      const targetClientId = activeBillTask?.clientId ?? billClientId;
      if (!targetClientId) throw new Error('Select a client to bill.');
      const { data, error } = await apiClient.POST('/api/v1/desk/billing-instructions', {
        body: {
          clientId: targetClientId,
          taskId: activeBillTask?.id ?? null,
          billToName: billToName.trim(),
          description: billDesc.trim(),
          feeAmount: Number(billFee),
          gstRatePercent: 18,
          isInterState: billInterState,
          delegatedToUserId: billDelegateId || null,
        },
      });
      if (error) throw new Error(extractProblemMessage(error, 'Failed to create billing instruction.'));
      return data;
    },
    onSuccess: (created) => {
      setBillMsg(
        `Billing instruction saved (${formatINR(created?.totalWithTax)} incl. GST) — Status: ${created?.status}`,
      );
      setActiveBillTask(null);
      setBillDesc('');
      queryClient.invalidateQueries({ queryKey: ['desk', 'billing-instructions'] });
    },
  });

  const followUpMutation = useMutation({
    mutationFn: async (id: string) => {
      const { error } = await apiClient.PUT('/api/v1/desk/collections-radar/{id}/follow-up', {
        params: { path: { id } },
        body: {
          remark: followUpRemark,
          nextFollowUpDate: followUpDate ? new Date(followUpDate).toISOString() : null,
        },
      });
      if (error) throw error;
    },
    onSuccess: () => {
      setFollowUpItemId(null);
      setFollowUpRemark('');
      queryClient.invalidateQueries({ queryKey: ['desk', 'collections-radar'] });
    },
  });

  const handleExportSelectedRadar = async () => {
    await downloadFile(
      '/api/v1/desk/collections-radar/export',
      `collection-radar-${new Date().toISOString().slice(0, 10)}.xlsx`,
      {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ itemIds: selectedRadarIds }),
      },
    ).catch(() => undefined);
  };

  const openFlexibleBillingForTask = (t: TaskRow) => {
    setActiveBillTask(t);
    setBillClientId(t.clientId);
    setBillToName(t.clientName);
    setBillDesc(t.title);
    setBillFee('15000');
    setBillMsg(null);
  };

  const feeNum = Number(billFee) || 0;
  const gstAmount = Math.round(feeNum * 0.18 * 100) / 100;
  const totalWithGst = feeNum + gstAmount;

  const hour = new Date().getHours();
  const greeting = hour < 12 ? 'Good morning' : hour < 17 ? 'Good afternoon' : 'Good evening';

  return (
    <div>
      <PageHeader
        title="Principal's Desk"
        subtitle={`${greeting}, ${user?.fullName ?? 'Partner'} • ${formatFinancialYear(selectedFy)} • Practice Control & Speed Flows`}
        actions={
          <div className="flex items-center gap-2">
            <Button size="sm" onClick={() => setAssignModalOpen(true)}>
              <Sparkles className="h-3.5 w-3.5" />
              Assign Work
            </Button>
            <Button variant="outline" size="sm" onClick={() => navigate('/tasks')}>
              Full Task Board <ArrowRight className="h-3.5 w-3.5" />
            </Button>
          </div>
        }
      />

      {/* Editorial KPI Summary Row */}
      <div className="mb-6 grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <Card className="p-4">
          <div className="text-[11px] font-semibold uppercase tracking-wider text-[#78716c]">Ready for Approval</div>
          <div className="mt-1.5 font-mono text-2xl font-semibold tabular-nums text-[#1c1917]">
            {allTasks.filter((t) => t.status === 'UnderReview').length}
          </div>
          <div className="mt-1 text-xs text-[#57534e]">Awaiting partner / manager sign-off</div>
        </Card>

        <Card className="p-4">
          <div className="text-[11px] font-semibold uppercase tracking-wider text-[#78716c]">Active Clients</div>
          <div className="mt-1.5 font-mono text-2xl font-semibold tabular-nums text-[#1c1917]">
            {clientsRes?.total ?? '—'}
          </div>
          <div className="mt-1 text-xs text-[#57534e]">Across statutory &amp; advisory retainers</div>
        </Card>

        {hasPermission('Invoices', 'View') && (
          <Card className="p-4">
            <div className="text-[11px] font-semibold uppercase tracking-wider text-[#78716c]">Queued Billing</div>
            <div className="mt-1.5 font-mono text-2xl font-semibold tabular-nums text-[#065f46]">
              {formatINR(totalQueuedBilling)}
            </div>
            <div className="mt-1 text-xs text-[#57534e]">Incl. 18% GST • {billingInstructions?.length ?? 0} instruction(s)</div>
          </Card>
        )}

        {hasPermission('Receipts', 'View') && (
          <Card className="p-4">
            <div className="text-[11px] font-semibold uppercase tracking-wider text-[#78716c]">Collection Radar</div>
            <div className="mt-1.5 font-mono text-2xl font-semibold tabular-nums text-rose-700">
              {formatINR(totalRadarOutstanding)}
            </div>
            <div className="mt-1 text-xs text-[#57534e]">{collectionsRadar?.length ?? 0} overdue receivable(s)</div>
          </Card>
        )}
      </div>

      {/* Quick-Assign Work Bar — Opens 3-Step Visual Box Selector Window */}
      <Card className="mb-6 border-[#065f46]/25 bg-white p-5 shadow-xs">
        <div className="flex flex-col gap-4 md:flex-row md:items-center md:justify-between">
          <div>
            <div className="flex items-center gap-2">
              <Sparkles className="h-4 w-4 text-[#065f46]" />
              <h2 className="font-serif text-lg font-semibold text-[#1c1917]">Quick-Assign Work</h2>
            </div>
            <p className="mt-0.5 text-xs text-[#57534e]">
              Launch the 3-step visual box picker: first choose Employee, then Client(s), then Predefined Work Pack.
            </p>
          </div>

          <div className="flex flex-wrap items-center gap-2.5">
            <div className="hidden sm:flex items-center gap-1.5 rounded-lg border border-[#e7e5e4] bg-[#faf8f5] px-3 py-1.5 text-xs text-[#57534e]">
              <UserCheck className="h-3.5 w-3.5 text-[#065f46]" />
              <span>1. Employee ({employees.length})</span>
              <span className="text-[#a8a29e]">→</span>
              <Building2 className="h-3.5 w-3.5 text-[#065f46]" />
              <span>2. Clients ({clients.length})</span>
              <span className="text-[#a8a29e]">→</span>
              <ClipboardList className="h-3.5 w-3.5 text-[#065f46]" />
              <span>3. Work Packs</span>
            </div>

            <Button type="button" onClick={() => setAssignModalOpen(true)}>
              <Sparkles className="h-4 w-4" />
              Open Assign Work Window
            </Button>
          </div>
        </div>

        {assignFeedback && (
          <div className="mt-3 rounded-md bg-[#ecfdf5] px-3 py-2 text-xs font-medium text-[#065f46]">
            {assignFeedback}
          </div>
        )}
      </Card>

      {/* 3-Step Box Selector Window */}
      <AssignWorkModal
        open={assignModalOpen}
        onClose={() => setAssignModalOpen(false)}
        employees={employees}
        clients={clients}
        selectedFy={selectedFy}
        onSuccess={(text) => setAssignFeedback(text)}
      />

      {/* 2-Column Action Workspace */}
      <div className="grid gap-6 lg:grid-cols-2">
        {/* LEFT COLUMN: Ready for Approval & 1-Click Flexible Billing */}
        <Card className="p-5 flex flex-col">
          <div className="mb-4 flex items-center justify-between border-b border-[#e7e5e4] pb-3">
            <div>
              <h2 className="font-serif text-xl font-semibold text-[#1c1917]">Ready for Approval &amp; Flexible Billing</h2>
              <p className="text-xs text-[#57534e]">Maker-checker review queue with 1-click fee override &amp; billing delegation.</p>
            </div>
            <Layers className="h-4 w-4 text-[#065f46]" />
          </div>

          <div className="space-y-3">
            {approvalQueue.length === 0 ? (
              <p className="py-6 text-center text-xs text-[#78716c]">No tasks currently awaiting approval or billing.</p>
            ) : (
              approvalQueue.slice(0, 6).map((t) => {
                const isSelfPreparer = user?.id === t.assigneeId;
                return (
                  <div key={t.id} className="rounded-lg border border-[#e7e5e4] bg-[#faf8f5]/60 p-3.5">
                    <div className="flex flex-wrap items-start justify-between gap-2">
                      <div>
                        <Link to={`/tasks/${t.id}`} className="text-sm font-semibold text-[#1c1917] hover:text-[#065f46]">
                          {t.title}
                        </Link>
                        <div className="mt-0.5 text-xs text-[#57534e]">
                          {t.clientName} • Assignee: {t.assigneeName || 'Unassigned'} • Due {formatDateIN(t.dueDate)}
                        </div>
                      </div>
                      <StatusBadge status={t.status} />
                    </div>

                    <div className="mt-3 flex flex-wrap items-center gap-2">
                      {t.status === 'UnderReview' && (
                        <>
                          <Button
                            size="sm"
                            disabled={isSelfPreparer || taskStatusMutation.isPending}
                            title={isSelfPreparer ? 'Segregation of duties: preparer cannot approve own work' : 'Approve task'}
                            onClick={() => taskStatusMutation.mutate({ id: t.id, newStatus: 'Approved' })}
                          >
                            {isSelfPreparer ? <Lock className="h-3 w-3" /> : <CheckCircle2 className="h-3.5 w-3.5" />}
                            Approve
                          </Button>
                          <Button
                            size="sm"
                            variant="outline"
                            disabled={taskStatusMutation.isPending}
                            onClick={() => taskStatusMutation.mutate({ id: t.id, newStatus: 'ReworkRequired' })}
                          >
                            <RefreshCcw className="h-3.5 w-3.5" />
                            Rework
                          </Button>
                        </>
                      )}

                      {t.status === 'Approved' && (
                        <Button
                          size="sm"
                          variant="outline"
                          disabled={taskStatusMutation.isPending}
                          onClick={() => taskStatusMutation.mutate({ id: t.id, newStatus: 'Completed' })}
                        >
                          <CheckCircle2 className="h-3.5 w-3.5 text-[#065f46]" />
                          Mark Completed
                        </Button>
                      )}

                      {hasPermission('Invoices', 'Create') && (
                        <Button size="sm" variant="secondary" onClick={() => openFlexibleBillingForTask(t)}>
                          <IndianRupee className="h-3.5 w-3.5" />
                          1-Click Bill
                        </Button>
                      )}
                    </div>
                  </div>
                );
              })
            )}
          </div>

          {/* 1-Click Flexible Billing Panel */}
          {hasPermission('Invoices', 'Create') && (
            <div className="mt-5 rounded-lg border border-[#065f46]/25 bg-[#faf8f5] p-4">
              <div className="mb-3 flex items-center justify-between">
                <h3 className="font-serif text-base font-semibold text-[#1c1917]">
                  1-Click Flexible Billing {activeBillTask ? `— ${activeBillTask.clientName}` : ''}
                </h3>
                {activeBillTask && (
                  <button onClick={() => setActiveBillTask(null)} className="text-xs text-[#57534e] underline cursor-pointer">
                    Clear selection
                  </button>
                )}
              </div>

              {billMsg && <div className="mb-3 rounded bg-[#ecfdf5] p-2.5 text-xs font-medium text-[#065f46]">{billMsg}</div>}

              <form
                onSubmit={(e) => {
                  e.preventDefault();
                  createBillingMutation.mutate();
                }}
                className="space-y-3"
              >
                {!activeBillTask && (
                  <div>
                    <Label>Client</Label>
                    <Select
                      value={billClientId}
                      onChange={(e) => {
                        const cid = e.target.value;
                        setBillClientId(cid);
                        const c = clients.find((x) => x.id === cid);
                        if (c && !billToName) setBillToName(c.name);
                      }}
                      required
                    >
                      <option value="">Select client...</option>
                      {clients.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
                    </Select>
                  </div>
                )}

                <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                  <div>
                    <Label>Bill-To Entity (Editable)</Label>
                    <Input value={billToName} onChange={(e) => setBillToName(e.target.value)} placeholder="Legal entity / group name" required />
                  </div>
                  <div>
                    <Label>Fee Amount (INR ₹)</Label>
                    <Input
                      type="number"
                      step="0.01"
                      value={billFee}
                      onChange={(e) => setBillFee(e.target.value)}
                      className="font-mono tabular-nums"
                      required
                    />
                  </div>
                </div>

                <div>
                  <Label>Billing Narration / Scope</Label>
                  <Input value={billDesc} onChange={(e) => setBillDesc(e.target.value)} placeholder="e.g. GSTR-3B & 2B Recon Fees" required />
                </div>

                <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                  <div>
                    <Label>Delegate Billing To</Label>
                    <Select value={billDelegateId} onChange={(e) => setBillDelegateId(e.target.value)}>
                      <option value="">Direct Queue (Partner Issued)</option>
                      {employees.map((emp) => (
                        <option key={emp.userId} value={emp.userId}>
                          Delegate: {emp.fullName}
                        </option>
                      ))}
                    </Select>
                  </div>
                  <div className="flex items-end pb-1">
                    <label className="flex items-center gap-2 text-xs font-medium text-[#57534e] cursor-pointer">
                      <input type="checkbox" checked={billInterState} onChange={(e) => setBillInterState(e.target.checked)} />
                      <span>Inter-State Supply (IGST 18%)</span>
                    </label>
                  </div>
                </div>

                <div className="flex flex-wrap items-center justify-between gap-2 rounded bg-white border border-[#e7e5e4] px-3 py-2 text-xs">
                  <span className="text-[#57534e]">
                    {billInterState ? 'IGST 18%' : 'CGST 9% + SGST 9%'}:{' '}
                    <span className="font-mono tabular-nums font-semibold text-[#1c1917]">{formatINR(gstAmount)}</span>
                  </span>
                  <span className="font-semibold text-[#1c1917]">
                    Total:{' '}
                    <span className="font-mono text-sm tabular-nums text-[#065f46]">{formatINR(totalWithGst)}</span>
                  </span>
                </div>

                <Button type="submit" size="sm" disabled={createBillingMutation.isPending}>
                  {billDelegateId ? 'Delegate Billing Instruction' : 'Queue 1-Click Bill'}
                </Button>
              </form>

              {(billingInstructions ?? []).length > 0 && (
                <div className="mt-4 border-t border-[#e7e5e4] pt-3 space-y-1.5">
                  <div className="text-[11px] font-semibold uppercase tracking-wider text-[#78716c]">Recent Billing Queue</div>
                  {(billingInstructions ?? []).slice(0, 3).map((b) => (
                    <div key={b.id} className="flex items-center justify-between text-xs bg-white rounded px-2.5 py-1.5 border border-[#e7e5e4]">
                      <div className="truncate pr-2">
                        <span className="font-medium text-[#1c1917]">{b.billToName}</span>
                        <span className="text-[#78716c]"> • {b.description}</span>
                      </div>
                      <div className="flex items-center gap-2 shrink-0">
                        <span className="font-mono font-semibold tabular-nums text-[#065f46]">{formatINR(b.totalWithTax)}</span>
                        <StatusBadge status={b.status === 'Delegated' ? 'PendingApproval' : 'Active'} label={b.status} />
                      </div>
                    </div>
                  ))}
                </div>
              )}
            </div>
          )}
        </Card>

        {/* RIGHT COLUMN: Collection Follow-Up Radar */}
        <Card className="p-5 flex flex-col">
          <div className="mb-4 flex flex-wrap items-center justify-between gap-2 border-b border-[#e7e5e4] pb-3">
            <div>
              <h2 className="font-serif text-xl font-semibold text-[#1c1917]">Collection Follow-Up Radar</h2>
              <p className="text-xs text-[#57534e]">Select overdue clients to log follow-up or export Excel reminder sheet.</p>
            </div>
            {hasPermission('Receipts', 'Export') && (
              <Button size="sm" variant="outline" onClick={handleExportSelectedRadar}>
                <Download className="h-3.5 w-3.5" />
                {selectedRadarIds.length > 0 ? `Export Selected (${selectedRadarIds.length})` : 'Export All (.xlsx)'}
              </Button>
            )}
          </div>

          {!hasPermission('Receipts', 'View') ? (
            <p className="py-10 text-center text-xs text-[#78716c]">Receipts view permission required.</p>
          ) : (
            <div className="space-y-2.5">
              {(collectionsRadar ?? []).length > 0 && (
                <div className="flex items-center justify-between px-1 text-xs text-[#57534e]">
                  <label className="flex items-center gap-2 cursor-pointer font-medium">
                    <input
                      type="checkbox"
                      checked={selectedRadarIds.length === (collectionsRadar?.length ?? 0) && (collectionsRadar?.length ?? 0) > 0}
                      onChange={(e) =>
                        setSelectedRadarIds(e.target.checked ? (collectionsRadar ?? []).map((x) => x.id) : [])
                      }
                    />
                    <span>Select all ({collectionsRadar?.length ?? 0})</span>
                  </label>
                  <span className="font-mono tabular-nums font-semibold text-[#1c1917]">
                    Total: {formatINR(totalRadarOutstanding)}
                  </span>
                </div>
              )}

              {(collectionsRadar ?? []).map((item) => {
                const checked = selectedRadarIds.includes(item.id);
                return (
                  <div key={item.id} className="rounded-lg border border-[#e7e5e4] bg-white p-3.5 hover:border-[#065f46]/30 transition-colors">
                    <div className="flex items-start gap-3">
                      <input
                        type="checkbox"
                        checked={checked}
                        onChange={() =>
                          setSelectedRadarIds((prev) =>
                            checked ? prev.filter((id) => id !== item.id) : [...prev, item.id],
                          )
                        }
                        className="mt-1 cursor-pointer"
                        aria-label={`Select ${item.clientName}`}
                      />
                      <div className="flex-1 min-w-0">
                        <div className="flex flex-wrap items-start justify-between gap-2">
                          <div>
                            <div className="text-sm font-semibold text-[#1c1917]">{item.clientName}</div>
                            <div className="text-xs text-[#57534e]">
                              <span className="font-mono">{item.invoiceNumber}</span> • Due {formatDateIN(item.dueDate)} ({item.daysOverdue}d overdue)
                            </div>
                          </div>
                          <div className="text-right">
                            <div className="font-mono text-sm font-semibold tabular-nums text-rose-700">
                              {formatINR(item.outstandingAmount)}
                            </div>
                            <StatusBadge
                              status={item.ageingBucket === '>90' ? 'Overdue' : 'PendingApproval'}
                              label={`${item.ageingBucket} Days`}
                            />
                          </div>
                        </div>

                        {item.lastRemark && (
                          <p className="mt-2 rounded bg-[#faf8f5] px-2.5 py-1.5 text-xs text-[#57534e]">
                            “{item.lastRemark}”
                            {item.nextFollowUpDate && (
                              <span className="ml-2 font-medium text-[#065f46]">• Next: {formatDateIN(item.nextFollowUpDate)}</span>
                            )}
                          </p>
                        )}

                        {followUpItemId === item.id ? (
                          <form
                            onSubmit={(e) => {
                              e.preventDefault();
                              followUpMutation.mutate(item.id);
                            }}
                            className="mt-2.5 flex flex-wrap gap-2"
                          >
                            <Input
                              value={followUpRemark}
                              onChange={(e) => setFollowUpRemark(e.target.value)}
                              placeholder="Enter follow-up remark..."
                              className="flex-1"
                              required
                            />
                            <Input type="date" value={followUpDate} onChange={(e) => setFollowUpDate(e.target.value)} className="w-36" />
                            <Button type="submit" size="sm">Save</Button>
                            <Button type="button" size="sm" variant="ghost" onClick={() => setFollowUpItemId(null)}>Cancel</Button>
                          </form>
                        ) : (
                          <div className="mt-2 flex items-center gap-3">
                            <button
                              type="button"
                              onClick={() => {
                                setFollowUpItemId(item.id);
                                setFollowUpRemark(item.lastRemark ?? '');
                              }}
                              className="text-xs font-medium text-[#065f46] hover:underline cursor-pointer"
                            >
                              + Log Follow-Up
                            </button>
                          </div>
                        )}
                      </div>
                    </div>
                  </div>
                );
              })}

              <div className="pt-2 text-right">
                <span className="inline-flex items-center gap-1.5 text-[11px] text-[#78716c]">
                  <FileSpreadsheet className="h-3.5 w-3.5" />
                  Billing, Revenue Recognized &amp; Collections remain strictly separated ledgers.
                </span>
              </div>
            </div>
          )}
        </Card>
      </div>
    </div>
  );
};

/* ═══════════════════════════════════════════════════════════════════════════
   SIMILAR LIMITED DESK FOR OTHER EMPLOYEES (Article / Senior / ReadOnly)
   ═══════════════════════════════════════════════════════════════════════════ */

const LimitedEmployeeDeskView: React.FC<{
  user: ReturnType<typeof useAuth>['user'];
  selectedFy: string;
  hasPermission: ReturnType<typeof useAuth>['hasPermission'];
}> = ({ user, selectedFy, hasPermission }) => {
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const canViewTasks = hasPermission('Tasks', 'View');
  const canViewClients = hasPermission('Clients', 'View');

  const { data: empDash } = useQuery({
    queryKey: ['tasks', 'employee-dashboard'],
    queryFn: async () => (await apiClient.GET('/api/v1/tasks/dashboard/employee')).data,
    enabled: canViewTasks,
  });

  const { data: scopedClients } = useQuery({
    queryKey: ['clients', 'scoped-count'],
    queryFn: async () => (await apiClient.GET('/api/v1/clients', { params: { query: { page: 1, pageSize: 5 } } })).data,
    enabled: canViewClients,
  });

  const { data: myTasksRes } = useQuery({
    queryKey: ['tasks', 'my-open-list', selectedFy],
    queryFn: async () =>
      (await apiClient.GET('/api/v1/tasks', { params: { query: { page: 1, pageSize: 50, financialYear: selectedFy } } })).data,
    enabled: canViewTasks,
  });

  const [deskNotice, setDeskNotice] = useState<string | null>(null);

  const statusMutation = useMutation({
    mutationFn: async ({ id, newStatus }: { id: string; newStatus: TaskStatus }) => {
      const { error } = await apiClient.PUT('/api/v1/tasks/{id}/status', { params: { path: { id } }, body: { newStatus } });
      if (error) throw new Error(extractProblemMessage(error, 'Failed to update task status.'));
      return newStatus;
    },
    onSuccess: (newStatus) => {
      setDeskNotice(
        newStatus === 'UnderReview'
          ? 'Task submitted for Principal review and approval.'
          : `Task status updated to ${newStatus}.`,
      );
      queryClient.invalidateQueries({ queryKey: ['tasks'] });
    },
    onError: (err: Error) => {
      setDeskNotice(err.message);
    },
  });

  const openAssignedTasks = useMemo(
    () =>
      (myTasksRes?.data ?? []).filter(
        (t) => t.status !== 'Completed' && t.status !== 'Cancelled' && t.status !== 'FiledDelivered',
      ),
    [myTasksRes],
  );

  return (
    <div>
      <PageHeader
        title="My Desk"
        subtitle={`${user?.fullName ?? 'Staff'} • ${user?.roles?.join(', ')} • ${formatFinancialYear(selectedFy)}`}
        actions={
          <Button variant="outline" size="sm" onClick={() => navigate('/tasks')}>
            Open My Tasks <ArrowRight className="h-3.5 w-3.5" />
          </Button>
        }
      />

      <AlertBanner variant="success" message={deskNotice} onDismiss={() => setDeskNotice(null)} />

      <div className="mb-6 grid gap-4 sm:grid-cols-2 lg:grid-cols-5">
        <Card className="p-4">
          <div className="text-[11px] font-semibold uppercase tracking-wider text-[#78716c]">Open Tasks</div>
          <div className="mt-1 font-mono text-2xl font-semibold tabular-nums text-[#1c1917]">{empDash?.myOpenTasks ?? 0}</div>
        </Card>
        <Card className="p-4">
          <div className="text-[11px] font-semibold uppercase tracking-wider text-[#78716c]">Due Today</div>
          <div className="mt-1 font-mono text-2xl font-semibold tabular-nums text-amber-700">{empDash?.dueTodayCount ?? 0}</div>
        </Card>
        <Card className="p-4">
          <div className="text-[11px] font-semibold uppercase tracking-wider text-[#78716c]">Overdue</div>
          <div className="mt-1 font-mono text-2xl font-semibold tabular-nums text-rose-700">{empDash?.overdueCount ?? 0}</div>
        </Card>
        <Card className="p-4">
          <div className="text-[11px] font-semibold uppercase tracking-wider text-[#78716c]">Rework Queue</div>
          <div className="mt-1 font-mono text-2xl font-semibold tabular-nums text-orange-700">{empDash?.reworkRequiredCount ?? 0}</div>
        </Card>
        <Card className="p-4">
          <div className="text-[11px] font-semibold uppercase tracking-wider text-[#78716c]">Assigned Clients</div>
          <div className="mt-1 font-mono text-2xl font-semibold tabular-nums text-[#065f46]">{scopedClients?.total ?? 0}</div>
        </Card>
      </div>

      <div className="grid gap-6 lg:grid-cols-2">
        <Card className="p-5">
          <h2 className="mb-3 flex items-center gap-2 font-serif text-lg font-semibold text-[#1c1917]">
            <AlertTriangle className="h-4 w-4 text-rose-600" /> Today &amp; Overdue Priorities
          </h2>
          <div className="space-y-2.5">
            {(empDash?.todayPriorities ?? []).length === 0 ? (
              <p className="py-6 text-center text-xs text-[#78716c]">No overdue or today-due items assigned to you.</p>
            ) : (
              empDash?.todayPriorities.map((t) => (
                <div key={t.id} className="rounded-lg border border-[#e7e5e4] bg-[#faf8f5]/70 p-3">
                  <div className="flex items-start justify-between gap-2">
                    <Link to={`/tasks/${t.id}`} className="text-sm font-semibold text-[#1c1917] hover:text-[#065f46]">
                      {t.title}
                    </Link>
                    <StatusBadge status={t.status} />
                  </div>
                  <div className="mt-1 text-xs text-[#57534e]">
                    {t.clientName} • Due {formatDateIN(t.dueDate)}
                  </div>
                  <div className="mt-2.5 flex flex-wrap gap-2">
                    {t.status !== 'InProgress' && t.status !== 'UnderReview' && t.status !== 'Approved' && (
                      <Button
                        size="sm"
                        variant="outline"
                        disabled={statusMutation.isPending}
                        onClick={() => statusMutation.mutate({ id: t.id, newStatus: 'InProgress' })}
                      >
                        In Progress
                      </Button>
                    )}
                    {t.status === 'UnderReview' ? (
                      <span className="inline-flex items-center gap-1 rounded bg-amber-50 px-2 py-1 text-[11px] font-medium text-amber-800">
                        <Clock className="h-3 w-3" /> Awaiting Principal Approval
                      </span>
                    ) : t.status !== 'Approved' ? (
                      <Button
                        size="sm"
                        disabled={statusMutation.isPending}
                        onClick={() => statusMutation.mutate({ id: t.id, newStatus: 'UnderReview' })}
                      >
                        Submit for Review
                      </Button>
                    ) : null}
                  </div>
                </div>
              ))
            )}
          </div>
        </Card>

        <Card className="p-5">
          <h2 className="mb-3 flex items-center gap-2 font-serif text-lg font-semibold text-[#1c1917]">
            <Clock className="h-4 w-4 text-[#065f46]" /> Upcoming &amp; Assigned Tasks
          </h2>
          <div className="space-y-2.5">
            {openAssignedTasks.length === 0 ? (
              <p className="py-6 text-center text-xs text-[#78716c]">No open tasks assigned to you.</p>
            ) : (
              openAssignedTasks.map((t) => (
                <div key={t.id} className="rounded-lg border border-[#e7e5e4] bg-white p-3 hover:border-[#065f46]/40 transition-colors">
                  <div className="flex items-center justify-between gap-2">
                    <Link to={`/tasks/${t.id}`} className="text-sm font-semibold text-[#1c1917] hover:text-[#065f46]">
                      {t.title}
                    </Link>
                    <StatusBadge status={t.status} />
                  </div>
                  <div className="mt-1 text-xs text-[#57534e]">
                    {t.clientName} • Due {formatDateIN(t.dueDate)}
                  </div>
                  <div className="mt-2.5 flex flex-wrap gap-2">
                    {t.status !== 'InProgress' && t.status !== 'UnderReview' && t.status !== 'Approved' && (
                      <Button
                        size="sm"
                        variant="outline"
                        disabled={statusMutation.isPending}
                        onClick={() => statusMutation.mutate({ id: t.id, newStatus: 'InProgress' })}
                      >
                        In Progress
                      </Button>
                    )}
                    {t.status === 'UnderReview' ? (
                      <span className="inline-flex items-center gap-1 rounded bg-amber-50 px-2 py-1 text-[11px] font-medium text-amber-800">
                        <Clock className="h-3 w-3" /> Awaiting Principal Approval
                      </span>
                    ) : t.status !== 'Approved' ? (
                      <Button
                        size="sm"
                        disabled={statusMutation.isPending}
                        onClick={() => statusMutation.mutate({ id: t.id, newStatus: 'UnderReview' })}
                      >
                        Submit for Review
                      </Button>
                    ) : null}
                  </div>
                </div>
              ))
            )}
          </div>
        </Card>
      </div>
    </div>
  );
};
