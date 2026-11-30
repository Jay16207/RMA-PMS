import React, { useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ArrowLeft, Copy, Link2, MessageSquare, RotateCcw, Trash2 } from 'lucide-react';
import { apiClient, extractProblemMessage } from '@/api/client';
import type { components } from '@/api/schema';
import { formatDateIN } from '@/lib/format';
import { PageHeader } from '@/components/common/PageHeader';
import { PermissionGate } from '@/components/common/PermissionGate';
import { StatusBadge } from '@/components/common/StatusBadge';
import { Button, Card, Input, Label, Select, Skeleton } from '@/components/ui/primitives';
import { TASK_STATUSES } from './TasksPage';

type TaskStatus = components['schemas']['TaskStatusEnum'];

export const TaskDetailPage: React.FC = () => {
  const { id = '' } = useParams();
  const navigate = useNavigate();
  const queryClient = useQueryClient();

  const [errMsg, setErrMsg] = useState<string | null>(null);
  const [subtaskTitle, setSubtaskTitle] = useState('');
  const [checkText, setCheckText] = useState('');
  const [depTaskId, setDepTaskId] = useState('');
  const [commentBody, setCommentBody] = useState('');
  const [reopenOpen, setReopenOpen] = useState(false);
  const [reopenReason, setReopenReason] = useState('');
  const [ackNo, setAckNo] = useState('');
  const [followUp, setFollowUp] = useState('');

  const { data: task, isLoading } = useQuery({
    queryKey: ['task', id],
    queryFn: async () => (await apiClient.GET('/api/v1/tasks/{id}', { params: { path: { id } } })).data,
    enabled: Boolean(id),
  });

  const { data: candidateTasks } = useQuery({
    queryKey: ['tasks', 'for-dep'],
    queryFn: async () => (await apiClient.GET('/api/v1/tasks', { params: { query: { page: 1, pageSize: 100 } } })).data?.data ?? [],
  });

  const refresh = () => queryClient.invalidateQueries({ queryKey: ['task', id] });

  const statusMutation = useMutation({
    mutationFn: async (newStatus: TaskStatus) => {
      const { error } = await apiClient.PUT('/api/v1/tasks/{id}/status', {
        params: { path: { id } },
        body: { newStatus },
      });
      if (error) throw error;
    },
    onSuccess: () => { setErrMsg(null); refresh(); },
    onError: (e) => setErrMsg(extractProblemMessage(e)),
  });

  const reopenMutation = useMutation({
    mutationFn: async () => {
      const { error } = await apiClient.POST('/api/v1/tasks/{id}/reopen', {
        params: { path: { id } },
        body: { reason: reopenReason, targetStatus: 'InProgress' },
      });
      if (error) throw error;
    },
    onSuccess: () => { setReopenOpen(false); setReopenReason(''); setErrMsg(null); refresh(); },
    onError: (e) => setErrMsg(extractProblemMessage(e)),
  });

  const cloneMutation = useMutation({
    mutationFn: async () => {
      const { data, error } = await apiClient.POST('/api/v1/tasks/{id}/clone', { params: { path: { id } } });
      if (error) throw error;
      return data;
    },
    onSuccess: (cloned) => { if (cloned) navigate(`/tasks/${cloned.id}`); },
  });

  const addSubtask = useMutation({
    mutationFn: async () => {
      await apiClient.POST('/api/v1/tasks/{id}/subtasks', { params: { path: { id } }, body: { title: subtaskTitle } });
    },
    onSuccess: () => { setSubtaskTitle(''); refresh(); },
  });

  const toggleSubtask = useMutation({
    mutationFn: async (subId: string) => {
      await apiClient.PUT('/api/v1/tasks/{id}/subtasks/{subtaskId}/toggle', { params: { path: { id, subtaskId: subId } } });
    },
    onSuccess: refresh,
  });

  const addChecklist = useMutation({
    mutationFn: async () => {
      await apiClient.POST('/api/v1/tasks/{id}/checklists', { params: { path: { id } }, body: { itemText: checkText, isRequired: true } });
    },
    onSuccess: () => { setCheckText(''); refresh(); },
  });

  const toggleChecklist = useMutation({
    mutationFn: async ({ itemId, isCompleted }: { itemId: string; isCompleted: boolean }) => {
      await apiClient.PUT('/api/v1/tasks/{id}/checklists/{itemId}', { params: { path: { id, itemId } }, body: { isCompleted } });
    },
    onSuccess: refresh,
  });

  const addDependency = useMutation({
    mutationFn: async () => {
      const { error } = await apiClient.POST('/api/v1/tasks/{id}/dependencies', {
        params: { path: { id } },
        body: { dependsOnTaskId: depTaskId },
      });
      if (error) throw error;
    },
    onSuccess: () => { setDepTaskId(''); setErrMsg(null); refresh(); },
    onError: (e) => setErrMsg(extractProblemMessage(e, 'Dependency cycle detected.')),
  });

  const removeDependency = useMutation({
    mutationFn: async (depId: string) => {
      await apiClient.DELETE('/api/v1/tasks/{id}/dependencies/{depId}', { params: { path: { id, depId } } });
    },
    onSuccess: refresh,
  });

  const addComment = useMutation({
    mutationFn: async () => {
      await apiClient.POST('/api/v1/tasks/{id}/comments', {
        params: { path: { id } },
        body: { body: commentBody, isInternalRemark: true },
      });
    },
    onSuccess: () => { setCommentBody(''); refresh(); },
  });

  const saveFilingMeta = useMutation({
    mutationFn: async () => {
      await apiClient.PUT('/api/v1/tasks/{id}', {
        params: { path: { id } },
        body: {
          filingAckNumber: ackNo || null,
          clientFollowUpStatus: followUp || null,
        },
      });
    },
    onSuccess: refresh,
  });

  if (isLoading) return <Skeleton className="h-72 w-full" />;
  if (!task) return <div className="p-8 text-center text-sm text-slate-500">Task not found or restricted.</div>;

  const estHours = Number(task.estimatedHours || 0);
  const actHours = Number(task.actualHours || 0);
  const pctHours = estHours > 0 ? Math.min(100, Math.round((actHours / estHours) * 100)) : 0;
  const isClosed = task.status === 'Completed' || task.status === 'Cancelled';

  return (
    <div>
      <PageHeader
        title={task.title}
        subtitle={`${task.clientName} • Due ${formatDateIN(task.dueDate)} • Priority: ${task.priority}`}
        actions={
          <div className="flex flex-wrap items-center gap-2">
            <StatusBadge status={task.status} />
            <PermissionGate module="Tasks" action="Create">
              <Button variant="outline" size="sm" onClick={() => cloneMutation.mutate()}>
                <Copy className="h-3.5 w-3.5" /> Clone
              </Button>
            </PermissionGate>
            {isClosed && (
              <PermissionGate module="Tasks" action="Reopen">
                <Button variant="outline" size="sm" onClick={() => setReopenOpen(true)}>
                  <RotateCcw className="h-3.5 w-3.5" /> Reopen
                </Button>
              </PermissionGate>
            )}
            <Button variant="outline" size="sm" onClick={() => navigate('/tasks')}>
              <ArrowLeft className="h-3.5 w-3.5" /> Back
            </Button>
          </div>
        }
      />

      {errMsg && <div className="mb-4 rounded border border-rose-200 bg-rose-50 p-3 text-xs font-medium text-rose-700">{errMsg}</div>}

      <div className="grid gap-6 lg:grid-cols-3">
        <div className="lg:col-span-2 space-y-6">
          {/* Workflow & Hours */}
          <Card className="p-5">
            <div className="flex flex-wrap items-center justify-between gap-4">
              <div className="flex flex-wrap items-end gap-3">
                <div>
                  <Label>Workflow Status (12 States)</Label>
                  <Select
                    value={task.status}
                    disabled={isClosed}
                    onChange={(e) => statusMutation.mutate(e.target.value as TaskStatus)}
                    className="max-w-xs"
                  >
                    {TASK_STATUSES.map((s) => <option key={s} value={s}>{s}</option>)}
                  </Select>
                </div>
                {!isClosed && task.status !== 'UnderReview' && task.status !== 'Approved' && (
                  <Button
                    size="sm"
                    disabled={statusMutation.isPending}
                    onClick={() => statusMutation.mutate('UnderReview')}
                  >
                    Submit for Approval
                  </Button>
                )}
              </div>
              <div className="w-56">
                <div className="flex justify-between text-xs text-slate-600 mb-1">
                  <span>Hours: {task.actualHours}h / {task.estimatedHours}h</span>
                  <span>{pctHours}%</span>
                </div>
                <div className="h-2 w-full rounded bg-slate-200 overflow-hidden">
                  <div className={`h-full ${pctHours > 100 ? 'bg-rose-500' : 'bg-emerald-500'}`} style={{ width: `${pctHours}%` }} />
                </div>
              </div>
            </div>
          </Card>

          {/* Subtasks & Checklists */}
          <div className="grid gap-6 md:grid-cols-2">
            <Card className="p-5">
              <h3 className="text-sm font-bold text-slate-900 mb-3">Subtasks ({task.subtasks.length})</h3>
              <ul className="space-y-2 mb-3 text-sm">
                {task.subtasks.map((s) => (
                  <li key={s.id} className="flex items-center gap-2">
                    <input type="checkbox" checked={s.isCompleted} onChange={() => toggleSubtask.mutate(s.id)} />
                    <span className={s.isCompleted ? 'line-through text-slate-400' : ''}>{s.title}</span>
                  </li>
                ))}
              </ul>
              <form onSubmit={(e) => { e.preventDefault(); addSubtask.mutate(); }} className="flex gap-2">
                <Input value={subtaskTitle} onChange={(e) => setSubtaskTitle(e.target.value)} placeholder="Add subtask..." required />
                <Button type="submit" size="sm">Add</Button>
              </form>
            </Card>

            <Card className="p-5">
              <h3 className="text-sm font-bold text-slate-900 mb-3">Checklist ({task.checklists.length})</h3>
              <ul className="space-y-2 mb-3 text-sm">
                {task.checklists.map((c) => (
                  <li key={c.id} className="flex items-center gap-2">
                    <input
                      type="checkbox"
                      checked={c.isCompleted}
                      onChange={() => toggleChecklist.mutate({ itemId: c.id, isCompleted: !c.isCompleted })}
                    />
                    <span className={c.isCompleted ? 'line-through text-slate-400' : ''}>{c.itemText}</span>
                  </li>
                ))}
              </ul>
              <form onSubmit={(e) => { e.preventDefault(); addChecklist.mutate(); }} className="flex gap-2">
                <Input value={checkText} onChange={(e) => setCheckText(e.target.value)} placeholder="Add checklist item..." required />
                <Button type="submit" size="sm">Add</Button>
              </form>
            </Card>
          </div>

          {/* Dependencies */}
          <Card className="p-5">
            <h3 className="flex items-center gap-2 text-sm font-bold text-slate-900 mb-3">
              <Link2 className="h-4 w-4" /> Dependencies (Cycle-Checked)
            </h3>
            <div className="space-y-2 mb-3">
              {task.dependencies.map((d) => (
                <div key={d.id} className="flex items-center justify-between rounded border border-slate-200 px-3 py-2 text-xs">
                  <div>
                    <span className="font-semibold text-slate-800">{d.dependsOnTaskTitle}</span>{' '}
                    <StatusBadge status={d.dependsOnStatus} />
                  </div>
                  <button onClick={() => removeDependency.mutate(d.id)} className="text-rose-500 hover:text-rose-700 cursor-pointer" aria-label="Remove dependency">
                    <Trash2 className="h-3.5 w-3.5" />
                  </button>
                </div>
              ))}
            </div>
            <form onSubmit={(e) => { e.preventDefault(); addDependency.mutate(); }} className="flex gap-2">
              <Select value={depTaskId} onChange={(e) => setDepTaskId(e.target.value)} required>
                <option value="">Select prerequisite task...</option>
                {(candidateTasks ?? []).filter((t) => t.id !== id).map((t) => (
                  <option key={t.id} value={t.id}>{t.title} ({t.clientName})</option>
                ))}
              </Select>
              <Button type="submit" size="sm">Link</Button>
            </form>
          </Card>

          {/* Comments */}
          <Card className="p-5">
            <h3 className="flex items-center gap-2 text-sm font-bold text-slate-900 mb-3">
              <MessageSquare className="h-4 w-4" /> Comments &amp; Internal Remarks
            </h3>
            <div className="space-y-2 mb-3">
              {task.comments.map((c) => (
                <div key={c.id} className="rounded bg-slate-50 border border-slate-200 p-3 text-xs">
                  <div className="flex justify-between font-semibold text-slate-700 mb-1">
                    <span>{c.authorName}</span>
                    <span className="text-slate-400">{formatDateIN(c.createdAt)}</span>
                  </div>
                  <p className="text-slate-800">{c.body}</p>
                </div>
              ))}
            </div>
            <form onSubmit={(e) => { e.preventDefault(); addComment.mutate(); }} className="flex gap-2">
              <Input value={commentBody} onChange={(e) => setCommentBody(e.target.value)} placeholder="Add internal remark..." required />
              <Button type="submit" size="sm">Post</Button>
            </form>
          </Card>
        </div>

        {/* Right Column: Filing Info & Status History */}
        <div className="space-y-6">
          <Card className="p-5">
            <h3 className="text-sm font-bold text-slate-900 mb-3">Client Follow-Up &amp; Filing Ack</h3>
            <form onSubmit={(e) => { e.preventDefault(); saveFilingMeta.mutate(); }} className="space-y-3">
              <div><Label>Client Follow-Up Status</Label><Input value={followUp || task.clientFollowUpStatus || ''} onChange={(e) => setFollowUp(e.target.value)} placeholder="Awaiting bank statement" /></div>
              <div><Label>Filing Acknowledgement No.</Label><Input value={ackNo || task.filingAckNumber || ''} onChange={(e) => setAckNo(e.target.value)} placeholder="ARN / Ack No." className="font-mono" /></div>
              <Button type="submit" size="sm">Save Tracking</Button>
            </form>
          </Card>

          <Card className="p-5">
            <h3 className="text-sm font-bold text-slate-900 mb-3">Immutable Status History</h3>
            <ol className="space-y-3 border-l-2 border-slate-200 pl-3 text-xs">
              {task.statusHistory.map((h) => (
                <li key={h.id}>
                  <div className="font-semibold text-slate-900">
                    {h.fromStatus ? `${h.fromStatus} → ${h.toStatus}` : h.toStatus}
                    {h.isReopen && <span className="ml-1.5 rounded bg-amber-100 px-1.5 py-0.5 text-[10px] text-amber-800">REOPEN</span>}
                  </div>
                  <div className="text-slate-500">{h.changedByName} • {formatDateIN(h.createdAt)}</div>
                  {h.remarks && <div className="mt-0.5 text-slate-700 italic">"{h.remarks}"</div>}
                </li>
              ))}
            </ol>
          </Card>
        </div>
      </div>

      {/* Authorized Reopen Modal */}
      {reopenOpen && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/40 p-4">
          <Card className="w-full max-w-md p-6">
            <h3 className="text-base font-bold text-slate-900 mb-2">Authorize Task Reopen</h3>
            <p className="text-xs text-slate-500 mb-3">Reopening a closed task is audited. Provide a mandatory reason.</p>
            <Input value={reopenReason} onChange={(e) => setReopenReason(e.target.value)} placeholder="Reason for reopening..." className="mb-4" />
            <div className="flex justify-end gap-2">
              <Button variant="outline" onClick={() => setReopenOpen(false)}>Cancel</Button>
              <Button onClick={() => reopenMutation.mutate()} disabled={!reopenReason.trim()}>Confirm Reopen</Button>
            </div>
          </Card>
        </div>
      )}
    </div>
  );
};
