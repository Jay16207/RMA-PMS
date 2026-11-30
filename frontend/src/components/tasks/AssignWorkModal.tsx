import React, { useMemo, useState } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import {
  ArrowLeft, ArrowRight, Building2, Check, CheckCircle2,
  ClipboardList, Plus, Search, Send, UserCheck, UserPlus, X,
} from 'lucide-react';
import { apiClient, extractProblemMessage } from '@/api/client';
import type { components } from '@/api/schema';
import { cn } from '@/lib/utils';
import { Button, Input, Label, Select } from '@/components/ui/primitives';

type EmployeeRow = components['schemas']['EmployeeDto'];
type ClientRow = components['schemas']['ClientListItemDto'];
type TaskPriority = components['schemas']['TaskPriority'];
type ClientType = components['schemas']['ClientType'];

export interface WorkPackOption {
  id: string;
  label: string;
  category: string;
  priority: TaskPriority;
  estimatedHours: number;
  period: string;
  description: string;
}

export const WORK_PACK_OPTIONS: WorkPackOption[] = [
  {
    id: 'gst-monthly',
    label: 'GST Monthly Pack (GSTR-1 / 3B / 2B Recon)',
    category: 'GST',
    priority: 'High',
    estimatedHours: 4,
    period: 'Nov 2026',
    description: 'Outward supplies, GSTR-2B ITC reconciliation, and GSTR-3B computation.',
  },
  {
    id: 'tax-audit',
    label: 'Tax Audit u/s 44AB (Form 3CA/3CB-3CD)',
    category: 'Tax Audit',
    priority: 'Critical',
    estimatedHours: 24,
    period: 'Annual',
    description: 'Trial balance scrutiny, Clause 44 GST breakup, and 3CD reporting.',
  },
  {
    id: 'itr-filing',
    label: 'Income Tax Return (ITR + 26AS / AIS)',
    category: 'Income Tax',
    priority: 'High',
    estimatedHours: 8,
    period: 'AY 2027-28',
    description: 'Computation of total income, 26AS/AIS/TIS matching, and e-filing.',
  },
  {
    id: 'roc-annual',
    label: 'ROC Annual Filing (AOC-4 & MGT-7)',
    category: 'ROC / MCA',
    priority: 'Medium',
    estimatedHours: 6,
    period: 'Annual',
    description: 'Board report, AOC-4 financial statements, and MGT-7 annual return.',
  },
  {
    id: 'tds-quarterly',
    label: 'TDS Quarterly Return (24Q / 26Q)',
    category: 'TDS / TCS',
    priority: 'High',
    estimatedHours: 5,
    period: 'Q3 2026-27',
    description: 'Challan verification, deductee PAN validation, and FVU filing.',
  },
  {
    id: 'advance-tax',
    label: 'Advance Tax Instalment Computation',
    category: 'Income Tax',
    priority: 'High',
    estimatedHours: 3,
    period: 'Q3 2026-27',
    description: 'Estimated taxable income review and challan 280 generation.',
  },
];

interface AssignWorkModalProps {
  open: boolean;
  onClose: () => void;
  employees: EmployeeRow[];
  clients: ClientRow[];
  selectedFy: string;
  onSuccess: (summaryText: string) => void;
}

export const AssignWorkModal: React.FC<AssignWorkModalProps> = ({
  open,
  onClose,
  employees,
  clients,
  selectedFy,
  onSuccess,
}) => {
  const queryClient = useQueryClient();

  const [step, setStep] = useState<1 | 2 | 3>(1);

  // Step 1: Employee
  const [empSearch, setEmpSearch] = useState('');
  const [empCadreFilter, setEmpCadreFilter] = useState('ALL');
  const [selectedEmployeeUserId, setSelectedEmployeeUserId] = useState<string | null>(null);

  // Step 2: Clients
  const [clientSearch, setClientSearch] = useState('');
  const [selectedClientIds, setSelectedClientIds] = useState<string[]>([]);
  const [oneTimeEnabled, setOneTimeEnabled] = useState(false);
  const [oneTimeName, setOneTimeName] = useState('');
  const [oneTimeType, setOneTimeType] = useState<ClientType>('Individual');
  const [oneTimePan, setOneTimePan] = useState('');

  // Step 3: Predefined Work Packs + Custom Task
  const [selectedPackIds, setSelectedPackIds] = useState<string[]>(['gst-monthly']);
  const [customEnabled, setCustomEnabled] = useState(false);
  const [customTitle, setCustomTitle] = useState('');
  const [customPriority, setCustomPriority] = useState<TaskPriority>('High');
  const [customHours, setCustomHours] = useState('4');
  const [dueDate, setDueDate] = useState(() => new Date(Date.now() + 7 * 86400_000).toISOString().slice(0, 10));
  const [errorMsg, setErrorMsg] = useState<string | null>(null);

  const filteredEmployees = useMemo(() => {
    const q = empSearch.trim().toLowerCase();
    return employees.filter((e) => {
      if (empCadreFilter !== 'ALL' && e.employeeType !== empCadreFilter) return false;
      if (!q) return true;
      return (
        e.fullName.toLowerCase().includes(q) ||
        (e.department ?? '').toLowerCase().includes(q) ||
        (e.employeeCode ?? '').toLowerCase().includes(q)
      );
    });
  }, [employees, empSearch, empCadreFilter]);

  const filteredClients = useMemo(() => {
    const q = clientSearch.trim().toLowerCase();
    return clients.filter((c) => {
      if (!q) return true;
      return (
        c.name.toLowerCase().includes(q) ||
        (c.clientCode ?? '').toLowerCase().includes(q) ||
        (c.primaryPan ?? '').toLowerCase().includes(q)
      );
    });
  }, [clients, clientSearch]);

  const selectedEmployee = employees.find((e) => e.userId === selectedEmployeeUserId);

  const toggleClient = (id: string) => {
    setSelectedClientIds((prev) => (prev.includes(id) ? prev.filter((x) => x !== id) : [...prev, id]));
  };

  const togglePack = (id: string) => {
    setSelectedPackIds((prev) => (prev.includes(id) ? prev.filter((x) => x !== id) : [...prev, id]));
  };

  const assignMutation = useMutation({
    mutationFn: async () => {
      const targetClients = [...selectedClientIds];
      if (oneTimeEnabled) {
        if (!oneTimeName.trim()) throw new Error('Enter a name for the One-Time Client.');
        const { data: created, error } = await apiClient.POST('/api/v1/clients', {
          body: {
            name: oneTimeName.trim(),
            clientType: oneTimeType,
            pan: oneTimePan.trim() ? oneTimePan.trim().toUpperCase() : null,
          },
        });
        if (error || !created) throw new Error(extractProblemMessage(error, 'Could not create one-time client.'));
        targetClients.push(created.id);
      }

      if (targetClients.length === 0) throw new Error('Select at least one client in Step 2.');

      const works: { title: string; priority: TaskPriority; hours: number; period: string }[] = selectedPackIds
        .map((pid) => WORK_PACK_OPTIONS.find((w) => w.id === pid))
        .filter((w): w is WorkPackOption => Boolean(w))
        .map((w) => ({ title: w.label, priority: w.priority, hours: w.estimatedHours, period: w.period }));

      if (customEnabled) {
        if (!customTitle.trim()) throw new Error('Enter a title for the Custom Task.');
        works.push({
          title: customTitle.trim(),
          priority: customPriority,
          hours: Number(customHours) || 2,
          period: 'Custom',
        });
      }

      if (works.length === 0) throw new Error('Select at least one predefined work pack or custom task.');

      let createdTasks = 0;
      for (const clientId of targetClients) {
        for (const w of works) {
          const { error } = await apiClient.POST('/api/v1/tasks', {
            body: {
              clientId,
              title: w.title,
              priority: w.priority,
              estimatedHours: w.hours,
              financialYear: selectedFy,
              compliancePeriod: w.period,
              dueDate: dueDate ? new Date(dueDate).toISOString() : null,
              assigneeId: selectedEmployeeUserId,
            },
          });
          if (error) throw new Error(extractProblemMessage(error, 'Failed to create task.'));
          createdTasks++;
        }
      }

      return { createdTasks, clientCount: targetClients.length };
    },
    onSuccess: ({ createdTasks, clientCount }) => {
      queryClient.invalidateQueries({ queryKey: ['tasks'] });
      queryClient.invalidateQueries({ queryKey: ['clients'] });
      const empLabel = selectedEmployee?.fullName ?? 'Unassigned Pool';
      onSuccess(`Assigned ${createdTasks} task(s) to ${empLabel} across ${clientCount} client(s).`);
      setStep(1);
      setSelectedClientIds([]);
      setOneTimeEnabled(false);
      setOneTimeName('');
      setOneTimePan('');
      setCustomEnabled(false);
      setCustomTitle('');
      setErrorMsg(null);
      onClose();
    },
    onError: (e: unknown) => {
      setErrorMsg(e instanceof Error ? e.message : 'Assignment failed.');
    },
  });

  if (!open) return null;

  const totalSelectedClients = selectedClientIds.length + (oneTimeEnabled && oneTimeName.trim() ? 1 : 0);
  const totalSelectedWorks = selectedPackIds.length + (customEnabled && customTitle.trim() ? 1 : 0);

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-[#1c1917]/50 p-3 sm:p-6 backdrop-blur-2xs">
      <div className="flex max-h-[92vh] w-full max-w-5xl flex-col overflow-hidden rounded-2xl border border-[#e7e5e4] bg-[#faf8f5] shadow-2xl">
        {/* Modal Header */}
        <div className="flex items-center justify-between border-b border-[#e7e5e4] bg-white px-6 py-4">
          <div>
            <h2 className="font-serif text-xl font-semibold text-[#1c1917]">Assign Work — 3-Step Visual Selector</h2>
            <p className="text-xs text-[#57534e]">Pick boxes directly — no dropdown hunting.</p>
          </div>
          <button
            type="button"
            onClick={onClose}
            aria-label="Close assign work window"
            className="rounded-md p-1.5 text-[#78716c] hover:bg-[#faf8f5] hover:text-[#1c1917] cursor-pointer"
          >
            <X className="h-5 w-5" />
          </button>
        </div>

        {/* 3-Step Indicator Bar */}
        <div className="grid grid-cols-3 gap-2 border-b border-[#e7e5e4] bg-white px-6 py-3">
          {[
            { num: 1 as const, label: '1. Select Employee', sub: selectedEmployee ? selectedEmployee.fullName : 'Choose team member', icon: UserCheck },
            { num: 2 as const, label: '2. Select Client(s)', sub: `${totalSelectedClients} selected`, icon: Building2 },
            { num: 3 as const, label: '3. Predefined Work', sub: `${totalSelectedWorks} pack(s) selected`, icon: ClipboardList },
          ].map((s) => {
            const active = step === s.num;
            const done = step > s.num;
            const Icon = s.icon;
            return (
              <button
                key={s.num}
                type="button"
                onClick={() => setStep(s.num)}
                className={cn(
                  'flex items-center gap-2.5 rounded-lg border px-3 py-2 text-left transition-all cursor-pointer',
                  active
                    ? 'border-[#065f46] bg-[#ecfdf5] text-[#065f46]'
                    : done
                      ? 'border-[#065f46]/30 bg-white text-[#1c1917]'
                      : 'border-[#e7e5e4] bg-[#faf8f5] text-[#57534e]',
                )}
              >
                <Icon className="h-4 w-4 shrink-0" />
                <div className="min-w-0">
                  <div className="text-xs font-bold truncate">{s.label}</div>
                  <div className="text-[11px] opacity-80 truncate">{s.sub}</div>
                </div>
              </button>
            );
          })}
        </div>

        {/* Step Body */}
        <div className="flex-1 overflow-y-auto p-6">
          {errorMsg && (
            <div className="mb-4 rounded-lg border border-rose-200 bg-rose-50 px-4 py-2.5 text-xs font-medium text-rose-700">
              {errorMsg}
            </div>
          )}

          {/* STEP 1: EMPLOYEE BOXES */}
          {step === 1 && (
            <div className="space-y-4">
              <div className="flex flex-wrap items-center justify-between gap-3">
                <div className="relative flex-1 min-w-56 max-w-sm">
                  <Search className="absolute left-3 top-2.5 h-4 w-4 text-[#78716c]" />
                  <Input
                    value={empSearch}
                    onChange={(e) => setEmpSearch(e.target.value)}
                    placeholder="Filter team member by name or dept..."
                    className="pl-9"
                  />
                </div>
                <div className="flex flex-wrap gap-1.5">
                  {['ALL', 'Partner', 'Manager', 'Senior', 'ArticleAssistant'].map((cadre) => (
                    <button
                      key={cadre}
                      type="button"
                      onClick={() => setEmpCadreFilter(cadre)}
                      className={cn(
                        'rounded-full border px-3 py-1 text-xs font-medium cursor-pointer transition-colors',
                        empCadreFilter === cadre
                          ? 'border-[#065f46] bg-[#065f46] text-white'
                          : 'border-[#e7e5e4] bg-white text-[#57534e] hover:bg-[#f5f3ef]',
                      )}
                    >
                      {cadre === 'ALL' ? 'All Staff' : cadre === 'ArticleAssistant' ? 'Articles' : cadre}
                    </button>
                  ))}
                </div>
              </div>

              <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
                {filteredEmployees.map((emp) => {
                  const selected = selectedEmployeeUserId === emp.userId;
                  return (
                    <button
                      key={emp.id}
                      type="button"
                      onClick={() => {
                        setSelectedEmployeeUserId(emp.userId);
                        setErrorMsg(null);
                      }}
                      className={cn(
                        'relative flex items-start gap-3 rounded-xl border p-4 text-left transition-all cursor-pointer',
                        selected
                          ? 'border-2 border-[#065f46] bg-[#ecfdf5]/70 shadow-xs'
                          : 'border-[#e7e5e4] bg-white hover:border-[#065f46]/40 hover:shadow-2xs',
                      )}
                    >
                      <div
                        className={cn(
                          'flex h-10 w-10 shrink-0 items-center justify-center rounded-full text-xs font-bold',
                          selected ? 'bg-[#065f46] text-white' : 'bg-[#f5f3ef] text-[#1c1917]',
                        )}
                      >
                        {emp.fullName.slice(0, 2).toUpperCase()}
                      </div>
                      <div className="min-w-0 flex-1">
                        <div className="font-semibold text-sm text-[#1c1917] truncate">{emp.fullName}</div>
                        <div className="text-xs text-[#57534e] truncate">{emp.employeeType} • {emp.department || 'General'}</div>
                        <div className="mt-1.5 font-mono text-[11px] text-[#78716c]">
                          {emp.employeeCode || 'STAFF'} • {emp.weeklyCapacityHours}h/wk
                        </div>
                      </div>
                      {selected && <CheckCircle2 className="h-5 w-5 shrink-0 text-[#065f46]" />}
                    </button>
                  );
                })}

                {/* Unassigned Pool Box */}
                <button
                  type="button"
                  onClick={() => setSelectedEmployeeUserId(null)}
                  className={cn(
                    'flex items-center gap-3 rounded-xl border border-dashed p-4 text-left transition-all cursor-pointer',
                    selectedEmployeeUserId === null
                      ? 'border-2 border-[#065f46] bg-[#ecfdf5]/50'
                      : 'border-[#e7e5e4] bg-white/70 hover:border-[#065f46]/40',
                  )}
                >
                  <div className="flex h-10 w-10 items-center justify-center rounded-full bg-[#faf8f5] text-xs font-bold text-[#57534e] border border-[#e7e5e4]">
                    —
                  </div>
                  <div>
                    <div className="text-sm font-semibold text-[#1c1917]">Leave Unassigned</div>
                    <div className="text-xs text-[#78716c]">Add to general team pool</div>
                  </div>
                </button>
              </div>
            </div>
          )}

          {/* STEP 2: CLIENT BOXES */}
          {step === 2 && (
            <div className="space-y-4">
              <div className="flex flex-wrap items-center justify-between gap-3">
                <div className="relative flex-1 min-w-56 max-w-sm">
                  <Search className="absolute left-3 top-2.5 h-4 w-4 text-[#78716c]" />
                  <Input
                    value={clientSearch}
                    onChange={(e) => setClientSearch(e.target.value)}
                    placeholder="Filter clients by name, code, or PAN..."
                    className="pl-9"
                  />
                </div>
                <div className="flex items-center gap-2">
                  <Button
                    type="button"
                    size="sm"
                    variant="outline"
                    onClick={() => setSelectedClientIds(filteredClients.map((c) => c.id))}
                  >
                    Select Filtered ({filteredClients.length})
                  </Button>
                  {selectedClientIds.length > 0 && (
                    <Button type="button" size="sm" variant="ghost" onClick={() => setSelectedClientIds([])}>
                      Clear
                    </Button>
                  )}
                </div>
              </div>

              <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
                {filteredClients.map((c) => {
                  const selected = selectedClientIds.includes(c.id);
                  return (
                    <button
                      key={c.id}
                      type="button"
                      onClick={() => toggleClient(c.id)}
                      className={cn(
                        'flex items-start justify-between gap-2 rounded-xl border p-3.5 text-left transition-all cursor-pointer',
                        selected
                          ? 'border-2 border-[#065f46] bg-[#ecfdf5]/70 shadow-xs'
                          : 'border-[#e7e5e4] bg-white hover:border-[#065f46]/40',
                      )}
                    >
                      <div className="min-w-0">
                        <div className="flex items-center gap-2">
                          {c.clientCode && <span className="font-mono text-[10px] font-semibold text-[#065f46]">{c.clientCode}</span>}
                          <span className="text-[11px] text-[#78716c] truncate">{c.clientType}</span>
                        </div>
                        <div className="mt-0.5 text-sm font-semibold text-[#1c1917] line-clamp-2">{c.name}</div>
                        <div className="mt-1 font-mono text-[11px] text-[#57534e]">
                          {c.primaryPan || 'No PAN'} {c.city ? `• ${c.city}` : ''}
                        </div>
                      </div>
                      <div
                        className={cn(
                          'mt-0.5 flex h-5 w-5 shrink-0 items-center justify-center rounded border',
                          selected ? 'border-[#065f46] bg-[#065f46] text-white' : 'border-[#d6d3d1] bg-white',
                        )}
                      >
                        {selected && <Check className="h-3.5 w-3.5" />}
                      </div>
                    </button>
                  );
                })}

                {/* Inline One-Time Client Box */}
                <div
                  className={cn(
                    'rounded-xl border border-dashed p-3.5 transition-all',
                    oneTimeEnabled ? 'border-2 border-[#065f46] bg-white sm:col-span-2 lg:col-span-3' : 'border-[#065f46]/40 bg-white/80',
                  )}
                >
                  <button
                    type="button"
                    onClick={() => setOneTimeEnabled((v) => !v)}
                    className="flex w-full items-center justify-between text-left cursor-pointer"
                  >
                    <div className="flex items-center gap-2">
                      <UserPlus className="h-4 w-4 text-[#065f46]" />
                      <span className="text-sm font-semibold text-[#065f46]">
                        {oneTimeEnabled ? 'One-Time Client Enabled' : 'Add One-Time / Walk-In Client'}
                      </span>
                    </div>
                    <span className="text-xs text-[#57534e]">{oneTimeEnabled ? 'Hide' : 'Click to enter'}</span>
                  </button>
                  {oneTimeEnabled && (
                    <div className="mt-3 grid gap-3 sm:grid-cols-3">
                      <div>
                        <Label>Client Name *</Label>
                        <Input value={oneTimeName} onChange={(e) => setOneTimeName(e.target.value)} placeholder="Walk-in Client Name" />
                      </div>
                      <div>
                        <Label>Entity Type</Label>
                        <Select value={oneTimeType} onChange={(e) => setOneTimeType(e.target.value as ClientType)}>
                          <option value="Individual">Individual</option>
                          <option value="PrivateLimitedCompany">Private Limited</option>
                          <option value="LLP">LLP</option>
                          <option value="PartnershipFirm">Partnership</option>
                          <option value="HUF">HUF</option>
                        </Select>
                      </div>
                      <div>
                        <Label>PAN (Optional)</Label>
                        <Input value={oneTimePan} onChange={(e) => setOneTimePan(e.target.value)} placeholder="AAACT0001A" className="font-mono uppercase" />
                      </div>
                    </div>
                  )}
                </div>
              </div>
            </div>
          )}

          {/* STEP 3: PREDEFINED WORK PACK BOXES */}
          {step === 3 && (
            <div className="space-y-5">
              <div className="grid gap-3 sm:grid-cols-2">
                {WORK_PACK_OPTIONS.map((pack) => {
                  const selected = selectedPackIds.includes(pack.id);
                  return (
                    <button
                      key={pack.id}
                      type="button"
                      onClick={() => togglePack(pack.id)}
                      className={cn(
                        'flex items-start justify-between gap-3 rounded-xl border p-4 text-left transition-all cursor-pointer',
                        selected
                          ? 'border-2 border-[#065f46] bg-[#ecfdf5]/70 shadow-xs'
                          : 'border-[#e7e5e4] bg-white hover:border-[#065f46]/40',
                      )}
                    >
                      <div>
                        <div className="flex items-center gap-2">
                          <span className="rounded bg-[#f5f3ef] px-2 py-0.5 text-[10px] font-bold uppercase tracking-wider text-[#065f46]">
                            {pack.category}
                          </span>
                          <span className="font-mono text-[11px] text-[#78716c]">{pack.estimatedHours}h • {pack.period}</span>
                        </div>
                        <div className="mt-1.5 text-sm font-semibold text-[#1c1917]">{pack.label}</div>
                        <p className="mt-1 text-xs text-[#57534e]">{pack.description}</p>
                      </div>
                      <div
                        className={cn(
                          'mt-1 flex h-5 w-5 shrink-0 items-center justify-center rounded border',
                          selected ? 'border-[#065f46] bg-[#065f46] text-white' : 'border-[#d6d3d1] bg-white',
                        )}
                      >
                        {selected && <Check className="h-3.5 w-3.5" />}
                      </div>
                    </button>
                  );
                })}
              </div>

              {/* Custom Task Box */}
              <div
                className={cn(
                  'rounded-xl border border-dashed p-4',
                  customEnabled ? 'border-2 border-[#065f46] bg-white' : 'border-[#065f46]/40 bg-white/80',
                )}
              >
                <button
                  type="button"
                  onClick={() => setCustomEnabled((v) => !v)}
                  className="flex w-full items-center justify-between text-left cursor-pointer"
                >
                  <span className="inline-flex items-center gap-2 text-sm font-semibold text-[#065f46]">
                    <Plus className="h-4 w-4" />
                    {customEnabled ? 'Custom Task Included' : 'Add Custom Task / Advisory Work'}
                  </span>
                  <span className="text-xs text-[#57534e]">{customEnabled ? 'Remove' : 'Click to define'}</span>
                </button>
                {customEnabled && (
                  <div className="mt-3 grid gap-3 sm:grid-cols-3">
                    <div className="sm:col-span-2">
                      <Label>Task Title *</Label>
                      <Input value={customTitle} onChange={(e) => setCustomTitle(e.target.value)} placeholder="e.g. Reply to Scrutiny Notice u/s 143(2)" />
                    </div>
                    <div>
                      <Label>Est. Hours</Label>
                      <Input type="number" step="0.5" value={customHours} onChange={(e) => setCustomHours(e.target.value)} />
                    </div>
                    <div className="sm:col-span-3 flex flex-wrap items-center gap-2">
                      <span className="text-xs font-semibold text-[#57534e]">Priority:</span>
                      {(['Low', 'Medium', 'High', 'Critical'] as TaskPriority[]).map((p) => (
                        <button
                          key={p}
                          type="button"
                          onClick={() => setCustomPriority(p)}
                          className={cn(
                            'rounded-full border px-3 py-1 text-xs font-medium cursor-pointer',
                            customPriority === p ? 'border-[#065f46] bg-[#065f46] text-white' : 'border-[#e7e5e4] bg-white text-[#57534e]',
                          )}
                        >
                          {p}
                        </button>
                      ))}
                    </div>
                  </div>
                )}
              </div>

              {/* Due Date & Summary */}
              <div className="flex flex-wrap items-end justify-between gap-4 rounded-xl border border-[#e7e5e4] bg-white p-4">
                <div>
                  <Label>Target Due Date</Label>
                  <div className="flex flex-wrap items-center gap-2">
                    <Input type="date" value={dueDate} onChange={(e) => setDueDate(e.target.value)} className="w-44" />
                    {[3, 7, 15, 30].map((days) => (
                      <Button
                        key={days}
                        type="button"
                        size="sm"
                        variant="outline"
                        onClick={() => setDueDate(new Date(Date.now() + days * 86400_000).toISOString().slice(0, 10))}
                      >
                        +{days}d
                      </Button>
                    ))}
                  </div>
                </div>
                <div className="text-right text-xs text-[#57534e]">
                  <div>
                    Assignee: <strong className="text-[#1c1917]">{selectedEmployee?.fullName ?? 'Unassigned Pool'}</strong>
                  </div>
                  <div>
                    Scope: <strong className="text-[#065f46]">{totalSelectedClients} client(s) × {totalSelectedWorks} pack(s)</strong>
                  </div>
                </div>
              </div>
            </div>
          )}
        </div>

        {/* Modal Footer Navigation */}
        <div className="flex items-center justify-between border-t border-[#e7e5e4] bg-white px-6 py-4">
          <div>
            {step > 1 && (
              <Button type="button" variant="outline" onClick={() => setStep((s) => (s === 3 ? 2 : 1))}>
                <ArrowLeft className="h-4 w-4" />
                Back
              </Button>
            )}
          </div>
          <div className="flex items-center gap-2">
            <Button type="button" variant="ghost" onClick={onClose}>
              Cancel
            </Button>
            {step < 3 ? (
              <Button
                type="button"
                onClick={() => {
                  if (step === 2 && totalSelectedClients === 0) {
                    setErrorMsg('Please select at least one client box or enable One-Time Client.');
                    return;
                  }
                  setErrorMsg(null);
                  setStep((s) => (s === 1 ? 2 : 3));
                }}
              >
                Next: {step === 1 ? 'Select Client(s)' : 'Select Work Pack'}
                <ArrowRight className="h-4 w-4" />
              </Button>
            ) : (
              <Button type="button" onClick={() => assignMutation.mutate()} disabled={assignMutation.isPending}>
                <Send className="h-4 w-4" />
                {assignMutation.isPending ? 'Assigning...' : 'Confirm & Assign Work'}
              </Button>
            )}
          </div>
        </div>
      </div>
    </div>
  );
};
