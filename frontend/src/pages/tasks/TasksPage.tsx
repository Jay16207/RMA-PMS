import React, { useMemo, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import type { ColumnDef } from '@tanstack/react-table';
import {
  AlertCircle, Calendar as CalendarIcon, Columns, Download,
  Plus, Repeat, Table as TableIcon, Upload, Users, X,
} from 'lucide-react';
import { apiClient, extractProblemMessage } from '@/api/client';
import type { components } from '@/api/schema';
import { useAuth } from '@/contexts/AuthContext';
import { formatDateIN, formatFinancialYear } from '@/lib/format';
import { DataTable } from '@/components/common/DataTable';
import { PageHeader } from '@/components/common/PageHeader';
import { PermissionGate } from '@/components/common/PermissionGate';
import { StatusBadge } from '@/components/common/StatusBadge';
import { Button, Card, Input, Label, Select } from '@/components/ui/primitives';

type TaskRow = components['schemas']['TaskListItemDto'];
type TaskStatus = components['schemas']['TaskStatusEnum'];
type TaskPriority = components['schemas']['TaskPriority'];

export const TASK_STATUSES: TaskStatus[] = [
  'NotStarted', 'InProgress', 'AwaitingClientInfo', 'AwaitingInternalInfo',
  'UnderReview', 'ReworkRequired', 'Approved', 'ReadyForFiling',
  'FiledDelivered', 'Completed', 'OnHold', 'Cancelled',
];

const SAVED_VIEWS = [
  { key: 'team', label: 'All / Team' },
  { key: 'my', label: 'My Tasks' },
  { key: 'client', label: 'Client-wise' },
  { key: 'partner', label: 'Partner-wise' },
  { key: 'manager', label: 'Manager-wise' },
  { key: 'overdue', label: 'Overdue' },
  { key: 'upcoming', label: 'Upcoming (7d)' },
  { key: 'blocked', label: 'Blocked' },
  { key: 'awaitingreview', label: 'Awaiting Review' },
  { key: 'completed', label: 'Completed' },
] as const;

export const TasksPage: React.FC = () => {
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const { selectedFy, hasPermission } = useAuth();

  const [savedView, setSavedView] = useState<string>('team');
  const [layout, setLayout] = useState<'table' | 'kanban' | 'calendar'>('table');
  const [page, setPage] = useState(1);
  const [search, setSearch] = useState('');
  const [clientFilter, setClientFilter] = useState('');
  const [priorityFilter, setPriorityFilter] = useState('');
  const [statusFilter, setStatusFilter] = useState('');
  const [periodFilter, setPeriodFilter] = useState('');
  const [selectedIds, setSelectedIds] = useState<string[]>([]);
  const [actionErr, setActionErr] = useState<string | null>(null);

  // Modals
  const [createOpen, setCreateOpen] = useState(false);
  const [bulkOpen, setBulkOpen] = useState(false);
  const [recurOpen, setRecurOpen] = useState(false);
  const [importOpen, setImportOpen] = useState(false);

  // Create Task state
  const [newTitle, setNewTitle] = useState('');
  const [newClientId, setNewClientId] = useState('');
  const [newTemplateId, setNewTemplateId] = useState('');
  const [newPriority, setNewPriority] = useState<TaskPriority>('Medium');
  const [newDueDate, setNewDueDate] = useState('');
  const [newEstHours, setNewEstHours] = useState('4');
  const [newAssigneeId, setNewAssigneeId] = useState('');
  const [newPeriod, setNewPeriod] = useState('');

  // Bulk assign
  const [bulkAssigneeId, setBulkAssigneeId] = useState('');

  // Recurring schedule
  const [recName, setRecName] = useState('');
  const [recClientId, setRecClientId] = useState('');
  const [recFreq, setRecFreq] = useState('Monthly');
  const [recDueDay, setRecDueDay] = useState('20');
  const [recNextRun, setRecNextRun] = useState('');

  // Import state
  const [importFile, setImportFile] = useState<File | null>(null);
  const [importResult, setImportResult] = useState<components['schemas']['TaskImportResultDto'] | null>(null);

  const effectivePageSize = layout === 'table' ? 25 : 200;

  const { data, isLoading } = useQuery({
    queryKey: ['tasks', savedView, layout, page, search, clientFilter, priorityFilter, statusFilter, periodFilter, selectedFy],
    queryFn: async () =>
      (
        await apiClient.GET('/api/v1/tasks', {
          params: {
            query: {
              page: layout === 'table' ? page : 1,
              pageSize: effectivePageSize,
              view: savedView,
              financialYear: selectedFy,
              clientId: clientFilter || undefined,
              priority: (priorityFilter || undefined) as TaskPriority | undefined,
              status: (statusFilter || undefined) as TaskStatus | undefined,
              compliancePeriod: periodFilter || undefined,
              search: search || undefined,
            },
          },
        })
      ).data,
  });

  const { data: clients } = useQuery({
    queryKey: ['clients', 'dropdown'],
    queryFn: async () => (await apiClient.GET('/api/v1/clients', { params: { query: { page: 1, pageSize: 200 } } })).data?.data ?? [],
  });

  const { data: employees } = useQuery({
    queryKey: ['employees', 'dropdown'],
    queryFn: async () => (await apiClient.GET('/api/v1/employees', { params: { query: { page: 1, pageSize: 200 } } })).data?.data ?? [],
    enabled: hasPermission('Employees', 'View'),
  });

  const { data: templates } = useQuery({
    queryKey: ['task-templates'],
    queryFn: async () => (await apiClient.GET('/api/v1/task-templates')).data ?? [],
    enabled: createOpen || recurOpen,
  });

  const transitionMutation = useMutation({
    mutationFn: async ({ id, newStatus }: { id: string; newStatus: TaskStatus }) => {
      const { error } = await apiClient.PUT('/api/v1/tasks/{id}/status', {
        params: { path: { id } },
        body: { newStatus },
      });
      if (error) throw error;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['tasks'] });
      setActionErr(null);
    },
    onError: (e) => setActionErr(extractProblemMessage(e, 'Status transition failed.')),
  });

  const createMutation = useMutation({
    mutationFn: async () => {
      const { error } = await apiClient.POST('/api/v1/tasks', {
        body: {
          title: newTitle,
          clientId: newClientId,
          templateId: newTemplateId || null,
          priority: newPriority,
          dueDate: newDueDate ? new Date(newDueDate).toISOString() : null,
          estimatedHours: Number(newEstHours) || 2,
          assigneeId: newAssigneeId || null,
          financialYear: selectedFy,
          compliancePeriod: newPeriod || null,
        },
      });
      if (error) throw error;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['tasks'] });
      setCreateOpen(false);
      setNewTitle('');
      setActionErr(null);
    },
    onError: (e) => setActionErr(extractProblemMessage(e, 'Failed to create task.')),
  });

  const bulkAssignMutation = useMutation({
    mutationFn: async () => {
      const { error } = await apiClient.POST('/api/v1/tasks/bulk-assign', {
        body: { taskIds: selectedIds, assigneeId: bulkAssigneeId || null },
      });
      if (error) throw error;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['tasks'] });
      setBulkOpen(false);
      setSelectedIds([]);
    },
  });

  const recurMutation = useMutation({
    mutationFn: async () => {
      const { error } = await apiClient.POST('/api/v1/recurring-schedules', {
        body: {
          name: recName,
          clientId: recClientId,
          frequency: recFreq,
          dueDayOfMonth: Number(recDueDay) || 20,
          nextRunDate: recNextRun ? new Date(recNextRun).toISOString() : new Date().toISOString(),
          financialYear: selectedFy,
        },
      });
      if (error) throw error;
    },
    onSuccess: () => {
      setRecurOpen(false);
      setRecName('');
    },
  });

  const handleImport = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!importFile) return;
    const form = new FormData();
    form.append('file', importFile);
    const res = await fetch('/api/v1/tasks/import', { method: 'POST', credentials: 'include', body: form });
    if (res.ok) {
      const json = (await res.json()) as components['schemas']['TaskImportResultDto'];
      setImportResult(json);
      if (Number(json.importedCount) > 0) queryClient.invalidateQueries({ queryKey: ['tasks'] });
    }
  };

  const toggleSelect = (id: string) => {
    setSelectedIds((prev) => (prev.includes(id) ? prev.filter((x) => x !== id) : [...prev, id]));
  };

  const tasks = useMemo(() => data?.data ?? [], [data]);

  const columns: ColumnDef<TaskRow, unknown>[] = [
    {
      id: 'select',
      header: '',
      cell: ({ row }) => (
        <input
          type="checkbox"
          checked={selectedIds.includes(row.original.id)}
          onClick={(e) => e.stopPropagation()}
          onChange={() => toggleSelect(row.original.id)}
          aria-label={`Select ${row.original.title}`}
        />
      ),
    },
    {
      accessorKey: 'title',
      header: 'Task',
      cell: ({ row }) => (
        <div>
          <div className="font-semibold text-slate-900">{row.original.title}</div>
          <div className="text-[11px] text-slate-500">
            {row.original.clientName} {row.original.compliancePeriod ? `• ${row.original.compliancePeriod}` : ''}
          </div>
        </div>
      ),
    },
    { accessorKey: 'status', header: 'Status', cell: ({ row }) => <StatusBadge status={row.original.status} /> },
    { accessorKey: 'priority', header: 'Priority', cell: ({ row }) => <StatusBadge status={row.original.priority === 'Critical' ? 'Overdue' : 'Draft'} label={row.original.priority} /> },
    {
      accessorKey: 'dueDate',
      header: 'Due Date',
      cell: ({ row }) => (
        <div className="flex items-center gap-1.5">
          <span>{formatDateIN(row.original.dueDate)}</span>
          {row.original.isEscalated && <StatusBadge status="Overdue" label="Escalated" />}
        </div>
      ),
    },
    { accessorKey: 'assigneeName', header: 'Assignee', cell: ({ row }) => row.original.assigneeName || 'Unassigned' },
    {
      id: 'hours',
      header: 'Est / Actual',
      cell: ({ row }) => (
        <span className="font-mono text-xs">
          {row.original.estimatedHours}h / {row.original.actualHours}h
        </span>
      ),
    },
  ];

  // Calendar grid (current month)
  const calendarDays = useMemo(() => {
    const now = new Date();
    const year = now.getUTCFullYear();
    const month = now.getUTCMonth();
    const daysInMonth = new Date(Date.UTC(year, month + 1, 0)).getUTCDate();
    return Array.from({ length: daysInMonth }, (_, i) => {
      const day = i + 1;
      const dateStr = `${year}-${String(month + 1).padStart(2, '0')}-${String(day).padStart(2, '0')}`;
      const dayTasks = tasks.filter((t) => t.dueDate?.startsWith(dateStr));
      return { day, dateStr, dayTasks };
    });
  }, [tasks]);

  return (
    <PermissionGate module="Tasks" action="View" showForbiddenScreen>
      <PageHeader
        title="Tasks & Assignments"
        subtitle={`12-status practice workflow • ${formatFinancialYear(selectedFy)}`}
        actions={
          <>
            {selectedIds.length > 0 && (
              <PermissionGate module="Tasks" action="Assign">
                <Button variant="outline" size="sm" onClick={() => setBulkOpen(true)}>
                  <Users className="h-3.5 w-3.5" />
                  Bulk Assign ({selectedIds.length})
                </Button>
              </PermissionGate>
            )}
            <PermissionGate module="Tasks" action="Create">
              <Button variant="outline" size="sm" onClick={() => setRecurOpen(true)}>
                <Repeat className="h-3.5 w-3.5" />
                Recurring
              </Button>
              <Button variant="outline" size="sm" onClick={() => setImportOpen(true)}>
                <Upload className="h-3.5 w-3.5" />
                Import
              </Button>
              <Button size="sm" onClick={() => setCreateOpen(true)}>
                <Plus className="h-4 w-4" />
                New Task
              </Button>
            </PermissionGate>
          </>
        }
      />

      {actionErr && (
        <div className="mb-4 flex items-center gap-2 rounded border border-rose-200 bg-rose-50 p-3 text-xs text-rose-700">
          <AlertCircle className="h-4 w-4 shrink-0" />
          <span>{actionErr}</span>
        </div>
      )}

      {/* Saved View Tabs + Layout Switcher */}
      <div className="mb-4 flex flex-wrap items-center justify-between gap-3 border-b border-slate-200 pb-3">
        <div className="flex flex-wrap gap-1.5">
          {SAVED_VIEWS.map((v) => (
            <Button
              key={v.key}
              variant={savedView === v.key ? 'primary' : 'ghost'}
              size="sm"
              onClick={() => {
                setSavedView(v.key);
                setPage(1);
              }}
            >
              {v.label}
            </Button>
          ))}
        </div>

        <div className="flex items-center gap-1 rounded-md border border-slate-200 bg-white p-0.5">
          <Button variant={layout === 'table' ? 'secondary' : 'ghost'} size="sm" onClick={() => setLayout('table')}>
            <TableIcon className="h-3.5 w-3.5" />
            Table
          </Button>
          <Button variant={layout === 'kanban' ? 'secondary' : 'ghost'} size="sm" onClick={() => setLayout('kanban')}>
            <Columns className="h-3.5 w-3.5" />
            Kanban
          </Button>
          <Button variant={layout === 'calendar' ? 'secondary' : 'ghost'} size="sm" onClick={() => setLayout('calendar')}>
            <CalendarIcon className="h-3.5 w-3.5" />
            Calendar
          </Button>
        </div>
      </div>

      {/* Unified Filter Bar */}
      <div className="mb-4 flex flex-wrap gap-2.5">
        <Input
          placeholder="Search title, code, or client..."
          value={search}
          onChange={(e) => { setSearch(e.target.value); setPage(1); }}
          className="max-w-xs"
        />
        <Select value={clientFilter} onChange={(e) => { setClientFilter(e.target.value); setPage(1); }} className="max-w-48">
          <option value="">All Clients</option>
          {(clients ?? []).map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
        </Select>
        <Select value={priorityFilter} onChange={(e) => { setPriorityFilter(e.target.value); setPage(1); }} className="max-w-36">
          <option value="">All Priorities</option>
          {['Low', 'Medium', 'High', 'Critical'].map((p) => <option key={p} value={p}>{p}</option>)}
        </Select>
        <Select value={statusFilter} onChange={(e) => { setStatusFilter(e.target.value); setPage(1); }} className="max-w-44">
          <option value="">All Statuses</option>
          {TASK_STATUSES.map((s) => <option key={s} value={s}>{s}</option>)}
        </Select>
        <Input
          placeholder="Period (e.g. Oct 2026)"
          value={periodFilter}
          onChange={(e) => { setPeriodFilter(e.target.value); setPage(1); }}
          className="max-w-40"
        />
      </div>

      {/* Layout Content */}
      {layout === 'table' && (
        <DataTable
          columns={columns}
          data={tasks}
          total={Number(data?.total ?? 0)}
          page={page}
          pageSize={25}
          onPageChange={setPage}
          isLoading={isLoading}
          onExport={() => window.open('/api/v1/tasks/export', '_blank', 'noopener')}
          onRowClick={(row) => navigate(`/tasks/${row.id}`)}
        />
      )}

      {layout === 'kanban' && (
        <div className="flex gap-3 overflow-x-auto pb-4">
          {TASK_STATUSES.map((colStatus) => {
            const colTasks = tasks.filter((t) => t.status === colStatus);
            return (
              <div
                key={colStatus}
                onDragOver={(e) => e.preventDefault()}
                onDrop={(e) => {
                  const taskId = e.dataTransfer.getData('text/plain');
                  if (taskId && hasPermission('Tasks', 'Edit')) {
                    transitionMutation.mutate({ id: taskId, newStatus: colStatus });
                  }
                }}
                className="w-72 shrink-0 rounded-lg border border-slate-200 bg-slate-100/80 p-3"
              >
                <div className="mb-2.5 flex items-center justify-between">
                  <StatusBadge status={colStatus} />
                  <span className="text-xs font-bold text-slate-600">{colTasks.length}</span>
                </div>
                <div className="space-y-2">
                  {colTasks.map((t) => (
                    <Card
                      key={t.id}
                      draggable={hasPermission('Tasks', 'Edit')}
                      onDragStart={(e) => e.dataTransfer.setData('text/plain', t.id)}
                      onClick={() => navigate(`/tasks/${t.id}`)}
                      className="p-3 cursor-pointer hover:border-slate-400 transition-colors"
                    >
                      <div className="text-xs font-bold text-slate-900 line-clamp-2">{t.title}</div>
                      <div className="mt-1 text-[11px] text-slate-500">{t.clientName}</div>
                      <div className="mt-2 flex items-center justify-between text-[11px] text-slate-600">
                        <span>{formatDateIN(t.dueDate)}</span>
                        <span className="font-medium">{t.priority}</span>
                      </div>
                    </Card>
                  ))}
                </div>
              </div>
            );
          })}
        </div>
      )}

      {layout === 'calendar' && (
        <div className="grid grid-cols-7 gap-2 rounded-lg border border-slate-200 bg-white p-4">
          {calendarDays.map((d) => (
            <div key={d.dateStr} className="min-h-24 rounded border border-slate-100 bg-slate-50/50 p-1.5">
              <div className="text-right text-[11px] font-semibold text-slate-500">{d.day}</div>
              <div className="mt-1 space-y-1">
                {d.dayTasks.map((t) => (
                  <button
                    key={t.id}
                    type="button"
                    onClick={() => navigate(`/tasks/${t.id}`)}
                    className="block w-full truncate rounded bg-slate-900 px-1.5 py-0.5 text-left text-[10px] text-white hover:bg-slate-700 cursor-pointer"
                    title={`${t.title} (${t.clientName})`}
                  >
                    {t.title}
                  </button>
                ))}
              </div>
            </div>
          ))}
        </div>
      )}

      {/* Create Task Modal */}
      {createOpen && (
        <div className="fixed inset-0 z-50 flex justify-end bg-slate-900/40">
          <div className="h-full w-full max-w-md overflow-y-auto bg-white p-6 shadow-2xl">
            <div className="flex items-center justify-between border-b border-slate-200 pb-3 mb-4">
              <h2 className="text-base font-bold text-slate-900">Create Task</h2>
              <button onClick={() => setCreateOpen(false)} className="text-slate-400 hover:text-slate-700 cursor-pointer"><X className="h-5 w-5" /></button>
            </div>
            <form onSubmit={(e) => { e.preventDefault(); createMutation.mutate(); }} className="space-y-3.5">
              <div>
                <Label>From Template (Optional)</Label>
                <Select
                  value={newTemplateId}
                  onChange={(e) => {
                    const id = e.target.value;
                    setNewTemplateId(id);
                    const tpl = (templates ?? []).find((x) => x.id === id);
                    if (tpl) {
                      setNewTitle(tpl.name);
                      setNewPriority(tpl.defaultPriority);
                      setNewEstHours(String(tpl.estimatedHours));
                    }
                  }}
                >
                  <option value="">Manual Task</option>
                  {(templates ?? []).map((t) => <option key={t.id} value={t.id}>{t.name}</option>)}
                </Select>
              </div>
              <div>
                <Label>Client *</Label>
                <Select value={newClientId} onChange={(e) => setNewClientId(e.target.value)} required>
                  <option value="">Select client...</option>
                  {(clients ?? []).map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
                </Select>
              </div>
              <div><Label>Title *</Label><Input value={newTitle} onChange={(e) => setNewTitle(e.target.value)} required /></div>
              <div className="grid grid-cols-2 gap-3">
                <div>
                  <Label>Priority</Label>
                  <Select value={newPriority} onChange={(e) => setNewPriority(e.target.value as TaskPriority)}>
                    {['Low', 'Medium', 'High', 'Critical'].map((p) => <option key={p} value={p}>{p}</option>)}
                  </Select>
                </div>
                <div><Label>Estimated Hours</Label><Input type="number" step="0.5" value={newEstHours} onChange={(e) => setNewEstHours(e.target.value)} /></div>
              </div>
              <div className="grid grid-cols-2 gap-3">
                <div><Label>Due Date</Label><Input type="date" value={newDueDate} onChange={(e) => setNewDueDate(e.target.value)} /></div>
                <div><Label>Compliance Period</Label><Input value={newPeriod} onChange={(e) => setNewPeriod(e.target.value)} placeholder="Nov 2026" /></div>
              </div>
              <div>
                <Label>Assignee</Label>
                <Select value={newAssigneeId} onChange={(e) => setNewAssigneeId(e.target.value)}>
                  <option value="">Unassigned</option>
                  {(employees ?? []).map((emp) => <option key={emp.userId} value={emp.userId}>{emp.fullName}</option>)}
                </Select>
              </div>
              <div className="flex justify-end gap-2 pt-3">
                <Button type="button" variant="outline" onClick={() => setCreateOpen(false)}>Cancel</Button>
                <Button type="submit" disabled={createMutation.isPending}>Create Task</Button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Bulk Assign Modal */}
      {bulkOpen && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/40 p-4">
          <Card className="w-full max-w-sm p-6">
            <h3 className="text-base font-bold text-slate-900 mb-3">Bulk Assign ({selectedIds.length} tasks)</h3>
            <Label>New Assignee</Label>
            <Select value={bulkAssigneeId} onChange={(e) => setBulkAssigneeId(e.target.value)} className="mb-4">
              <option value="">Select staff...</option>
              {(employees ?? []).map((emp) => <option key={emp.userId} value={emp.userId}>{emp.fullName}</option>)}
            </Select>
            <div className="flex justify-end gap-2">
              <Button variant="outline" onClick={() => setBulkOpen(false)}>Cancel</Button>
              <Button onClick={() => bulkAssignMutation.mutate()} disabled={!bulkAssigneeId}>Apply</Button>
            </div>
          </Card>
        </div>
      )}

      {/* Recurring Schedule Modal */}
      {recurOpen && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/40 p-4">
          <Card className="w-full max-w-md p-6">
            <h3 className="text-base font-bold text-slate-900 mb-3">Create Recurring Schedule</h3>
            <form onSubmit={(e) => { e.preventDefault(); recurMutation.mutate(); }} className="space-y-3">
              <div><Label>Schedule Name</Label><Input value={recName} onChange={(e) => setRecName(e.target.value)} placeholder="Monthly GSTR-3B" required /></div>
              <div>
                <Label>Client</Label>
                <Select value={recClientId} onChange={(e) => setRecClientId(e.target.value)} required>
                  <option value="">Select client...</option>
                  {(clients ?? []).map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
                </Select>
              </div>
              <div className="grid grid-cols-2 gap-3">
                <div>
                  <Label>Frequency</Label>
                  <Select value={recFreq} onChange={(e) => setRecFreq(e.target.value)}>
                    <option value="Monthly">Monthly</option>
                    <option value="Quarterly">Quarterly</option>
                    <option value="Annually">Annually</option>
                  </Select>
                </div>
                <div><Label>Due Day</Label><Input type="number" min={1} max={28} value={recDueDay} onChange={(e) => setRecDueDay(e.target.value)} /></div>
              </div>
              <div><Label>Next Run Date</Label><Input type="date" value={recNextRun} onChange={(e) => setRecNextRun(e.target.value)} required /></div>
              <div className="flex justify-end gap-2 pt-2">
                <Button type="button" variant="outline" onClick={() => setRecurOpen(false)}>Cancel</Button>
                <Button type="submit">Save Schedule</Button>
              </div>
            </form>
          </Card>
        </div>
      )}

      {/* Import Tasks Modal */}
      {importOpen && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/40 p-4">
          <Card className="w-full max-w-lg p-6">
            <div className="flex justify-between items-center mb-3">
              <h3 className="text-base font-bold text-slate-900">Bulk Task Excel Import</h3>
              <button onClick={() => setImportOpen(false)} className="text-slate-400 hover:text-slate-700 cursor-pointer"><X className="h-4 w-4" /></button>
            </div>
            <p className="text-xs text-slate-500 mb-3">Columns: Title, Client (Name or Code), Priority, DueDate, EstHours, FY, Period</p>
            <form onSubmit={handleImport} className="space-y-3">
              <input type="file" accept=".xlsx" onChange={(e) => setImportFile(e.target.files?.[0] ?? null)} className="text-xs" />
              <div className="flex gap-2">
                <Button type="submit" size="sm" disabled={!importFile}>Upload &amp; Validate</Button>
                <Button type="button" variant="outline" size="sm" onClick={() => window.open('/api/v1/tasks/export', '_blank', 'noopener')}>
                  <Download className="h-3.5 w-3.5" /> Export Excel
                </Button>
              </div>
            </form>
            {importResult && (
              <div className="mt-4 text-xs">
                <div>Total: {importResult.totalRows} • Imported: {importResult.importedCount} • Errors: {importResult.errorCount}</div>
                {importResult.errors.map((err, i) => (
                  <div key={i} className="text-rose-600 mt-1">Row {err.rowNumber}: {err.error}</div>
                ))}
              </div>
            )}
          </Card>
        </div>
      )}
    </PermissionGate>
  );
};
