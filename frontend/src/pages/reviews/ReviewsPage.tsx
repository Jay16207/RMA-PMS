import React, { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CheckCircle2, RotateCcw, ShieldCheck, XCircle } from 'lucide-react';
import { Link } from 'react-router-dom';
import { extractProblemMessage } from '@/api/client';
import { useAuth } from '@/contexts/AuthContext';
import { formatDateIN } from '@/lib/format';
import { cn } from '@/lib/utils';

interface ApprovalRecord {
  id: string;
  reviewerName: string;
  decision: string;
  remarks: string;
  decidedAt: string;
}

interface ReviewCycle {
  id: string;
  taskId: string;
  taskTitle: string;
  clientId: string;
  clientName: string;
  cycleNumber: number;
  level: string;
  preparerId: string;
  preparerName: string;
  assignedReviewerName?: string | null;
  status: string;
  checklistCompletedCount: number;
  checklistTotalCount: number;
  submittedAt: string;
  completedAt?: string | null;
  summaryRemarks?: string | null;
  approvals: ApprovalRecord[];
}

export const ReviewsPage: React.FC = () => {
  const { user, hasPermission } = useAuth();
  const qc = useQueryClient();
  const canApprove = hasPermission('Tasks', 'Approve');

  const [statusFilter, setStatusFilter] = useState('PendingReview');
  const [selectedId, setSelectedId] = useState<string>('');
  const [remarks, setRemarks] = useState('');
  const [banner, setBanner] = useState<string | null>(null);
  const [errorMsg, setErrorMsg] = useState<string | null>(null);

  const reviewsQuery = useQuery({
    queryKey: ['reviews', statusFilter],
    queryFn: async () => {
      const qs = statusFilter ? `?status=${encodeURIComponent(statusFilter)}` : '';
      const res = await fetch(`/api/v1/reviews${qs}`, { credentials: 'include' });
      if (!res.ok) throw new Error('Failed to load review queue');
      return (await res.json()) as ReviewCycle[];
    },
  });

  const decideMutation = useMutation({
    mutationFn: async ({ id, decision }: { id: string; decision: 'Approved' | 'ReworkRequested' | 'Rejected' }) => {
      const res = await fetch(`/api/v1/reviews/${id}/decide`, {
        method: 'POST',
        credentials: 'include',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ decision, remarks }),
      });
      if (!res.ok) throw new Error(extractProblemMessage(await res.json().catch(() => null), 'Decision failed'));
      return res.json();
    },
    onSuccess: (_, vars) => {
      setBanner(`Review decision "${vars.decision}" recorded with audit trail.`);
      setErrorMsg(null);
      setRemarks('');
      qc.invalidateQueries({ queryKey: ['reviews'] });
    },
    onError: (e: Error) => setErrorMsg(e.message),
  });

  const items = reviewsQuery.data ?? [];
  const selected = items.find((r) => r.id === selectedId) ?? items[0] ?? null;
  const isSelfPrepared = !!selected && !!user && selected.preparerId === user.id;

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <h1 className="font-serif text-3xl font-semibold tracking-tight text-[#1c1917]">
            Maker-Checker Review Queue
          </h1>
          <p className="mt-1 text-sm text-[#57534e]">
            Multi-level review cycles (Preparer → Reviewer → Manager → Partner) with strict segregation of duties.
          </p>
        </div>
        <div className="flex items-center gap-1 rounded-xl border border-[#e7e5e4] bg-white p-1.5">
          {['PendingReview', 'Approved', 'ReworkRequested', ''].map((s) => (
            <button
              key={s || 'all'}
              type="button"
              onClick={() => setStatusFilter(s)}
              className={cn(
                'rounded-lg px-3 py-1.5 text-xs font-semibold cursor-pointer',
                statusFilter === s ? 'bg-[#065f46] text-white' : 'text-[#57534e] hover:bg-[#faf8f5]',
              )}
            >
              {s || 'All Cycles'}
            </button>
          ))}
        </div>
      </div>

      {banner && <div className="rounded-lg border border-emerald-200 bg-[#ecfdf5] px-4 py-2.5 text-xs font-medium text-[#065f46]">{banner}</div>}
      {errorMsg && <div className="rounded-lg border border-red-200 bg-red-50 px-4 py-2.5 text-xs font-medium text-red-700">{errorMsg}</div>}

      <div className="grid grid-cols-1 gap-5 lg:grid-cols-12">
        {/* Queue List */}
        <div className="rounded-xl border border-[#e7e5e4] bg-white p-3 lg:col-span-5 space-y-2">
          {items.length === 0 ? (
            <div className="py-10 text-center text-xs text-[#78716c]">No review cycles in this queue.</div>
          ) : (
            items.map((r) => (
              <button
                key={r.id}
                type="button"
                onClick={() => setSelectedId(r.id)}
                className={cn(
                  'w-full rounded-lg border p-3.5 text-left transition-all cursor-pointer',
                  selected?.id === r.id ? 'border-[#065f46] bg-[#ecfdf5]/50' : 'border-[#e7e5e4] hover:border-[#065f46]/40',
                )}
              >
                <div className="flex items-center justify-between gap-2">
                  <span className="rounded-full bg-stone-100 px-2 py-0.5 text-[10px] font-semibold text-[#57534e]">
                    {r.level} Level • Cycle #{r.cycleNumber}
                  </span>
                  <span className={cn(
                    'rounded-full px-2 py-0.5 text-[10px] font-semibold',
                    r.status === 'Approved' ? 'bg-emerald-50 text-emerald-700' : r.status === 'PendingReview' ? 'bg-amber-50 text-amber-800' : 'bg-red-50 text-red-700',
                  )}>
                    {r.status}
                  </span>
                </div>
                <div className="mt-1.5 font-serif text-sm font-semibold text-[#1c1917]">{r.taskTitle}</div>
                <div className="text-xs text-[#57534e]">
                  {r.clientName} • Maker: {r.preparerName}
                </div>
              </button>
            ))
          )}
        </div>

        {/* Split-View Detail & Decision Panel */}
        <div className="rounded-xl border border-[#e7e5e4] bg-white p-5 lg:col-span-7">
          {!selected ? (
            <div className="py-12 text-center text-xs text-[#78716c]">Select a review item from the queue to inspect checklist &amp; sign off.</div>
          ) : (
            <div className="space-y-4">
              <div className="flex items-start justify-between border-b border-[#e7e5e4] pb-3">
                <div>
                  <h2 className="font-serif text-xl font-semibold text-[#1c1917]">{selected.taskTitle}</h2>
                  <p className="text-xs text-[#57534e]">
                    {selected.clientName} • Prepared by <strong>{selected.preparerName}</strong> • Submitted {formatDateIN(selected.submittedAt)}
                  </p>
                </div>
                <Link to={`/tasks/${selected.taskId}`} className="rounded-lg border border-[#d6d3d1] px-3 py-1.5 text-xs font-semibold text-[#1c1917] hover:bg-[#faf8f5]">
                  Open Task
                </Link>
              </div>

              <div className="grid grid-cols-3 gap-3 rounded-lg bg-[#faf8f5] p-3 text-xs">
                <div>
                  <div className="text-[#78716c]">Review Level</div>
                  <div className="font-semibold">{selected.level}</div>
                </div>
                <div>
                  <div className="text-[#78716c]">Checklist Verified</div>
                  <div className="font-mono font-semibold text-[#065f46]">{selected.checklistCompletedCount} / {selected.checklistTotalCount}</div>
                </div>
                <div>
                  <div className="text-[#78716c]">Assigned Checker</div>
                  <div className="font-semibold">{selected.assignedReviewerName || 'Any Reviewer'}</div>
                </div>
              </div>

              {selected.summaryRemarks && (
                <div className="rounded-lg border border-[#e7e5e4] p-3 text-xs">
                  <div className="font-semibold text-[#57534e]">Preparer Submission Note:</div>
                  <p className="mt-1 text-[#1c1917]">{selected.summaryRemarks}</p>
                </div>
              )}

              {selected.status === 'PendingReview' && canApprove && (
                <div className="space-y-3 rounded-xl border border-[#e7e5e4] bg-[#faf8f5]/60 p-4">
                  <div className="flex items-center gap-2 text-xs font-semibold text-[#1c1917]">
                    <ShieldCheck className="h-4 w-4 text-[#065f46]" />
                    Checker Sign-Off Decision
                  </div>

                  {isSelfPrepared && (
                    <div className="rounded-lg border border-amber-300 bg-amber-50 px-3 py-2 text-xs font-medium text-amber-900">
                      Maker-Checker Rule Active: You prepared this submission, so self-approval is disabled. Another partner/reviewer must approve.
                    </div>
                  )}

                  <textarea
                    value={remarks}
                    onChange={(e) => setRemarks(e.target.value)}
                    rows={3}
                    placeholder="Enter mandatory review remarks (working paper check notes, qualification/rework feedback)..."
                    className="w-full rounded-lg border border-[#d6d3d1] bg-white p-2.5 text-xs"
                  />

                  <div className="flex flex-wrap gap-2">
                    <button
                      type="button"
                      disabled={isSelfPrepared || !remarks.trim() || decideMutation.isPending}
                      title={isSelfPrepared ? 'Segregation of duties: preparer cannot self-approve' : 'Approve & sign off'}
                      onClick={() => decideMutation.mutate({ id: selected.id, decision: 'Approved' })}
                      className="inline-flex items-center gap-1.5 rounded-lg bg-[#065f46] px-4 py-2 text-xs font-semibold text-white disabled:opacity-40 cursor-pointer"
                    >
                      <CheckCircle2 className="h-3.5 w-3.5" /> Approve &amp; Sign Off
                    </button>
                    <button
                      type="button"
                      disabled={!remarks.trim() || decideMutation.isPending}
                      onClick={() => decideMutation.mutate({ id: selected.id, decision: 'ReworkRequested' })}
                      className="inline-flex items-center gap-1.5 rounded-lg border border-amber-300 bg-amber-50 px-3.5 py-2 text-xs font-semibold text-amber-900 disabled:opacity-40 cursor-pointer"
                    >
                      <RotateCcw className="h-3.5 w-3.5" /> Request Rework
                    </button>
                    <button
                      type="button"
                      disabled={!remarks.trim() || decideMutation.isPending}
                      onClick={() => decideMutation.mutate({ id: selected.id, decision: 'Rejected' })}
                      className="inline-flex items-center gap-1.5 rounded-lg border border-red-300 bg-red-50 px-3.5 py-2 text-xs font-semibold text-red-700 disabled:opacity-40 cursor-pointer"
                    >
                      <XCircle className="h-3.5 w-3.5" /> Reject
                    </button>
                  </div>
                </div>
              )}

              {selected.approvals.length > 0 && (
                <div className="space-y-2 pt-2">
                  <div className="text-[11px] font-semibold uppercase tracking-wider text-[#78716c]">Review History</div>
                  {selected.approvals.map((a) => (
                    <div key={a.id} className="rounded-lg border border-[#e7e5e4] p-2.5 text-xs">
                      <div className="flex items-center justify-between">
                        <span className="font-semibold text-[#1c1917]">{a.reviewerName} — {a.decision}</span>
                        <span className="text-[11px] text-[#78716c]">{formatDateIN(a.decidedAt)}</span>
                      </div>
                      <p className="mt-1 text-[#57534e]">{a.remarks}</p>
                    </div>
                  ))}
                </div>
              )}
            </div>
          )}
        </div>
      </div>
    </div>
  );
};
