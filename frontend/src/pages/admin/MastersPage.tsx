import React, { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Plus } from 'lucide-react';
import { apiClient } from '@/api/client';
import { formatDateIN, formatFinancialYear, formatINR } from '@/lib/format';
import { PageHeader } from '@/components/common/PageHeader';
import { PermissionGate } from '@/components/common/PermissionGate';
import { StatusBadge } from '@/components/common/StatusBadge';
import { Button, Card, Input, Label } from '@/components/ui/primitives';

export const MastersPage: React.FC = () => {
  const queryClient = useQueryClient();
  const [tab, setTab] = useState<'departments' | 'fy' | 'services'>('departments');

  // Form states
  const [deptName, setDeptName] = useState('');
  const [deptCode, setDeptCode] = useState('');
  const [svcName, setSvcName] = useState('');
  const [svcCode, setSvcCode] = useState('');
  const [svcRate, setSvcRate] = useState('');
  const [fyLabel, setFyLabel] = useState('');

  const { data: depts } = useQuery({
    queryKey: ['admin', 'departments'],
    queryFn: async () => (await apiClient.GET('/api/v1/admin/departments')).data ?? [],
  });

  const { data: fys } = useQuery({
    queryKey: ['admin', 'financial-years'],
    queryFn: async () => (await apiClient.GET('/api/v1/admin/financial-years')).data ?? [],
  });

  const { data: services } = useQuery({
    queryKey: ['admin', 'services'],
    queryFn: async () => (await apiClient.GET('/api/v1/admin/services')).data ?? [],
  });

  const addDept = useMutation({
    mutationFn: async () => {
      await apiClient.POST('/api/v1/admin/departments', { body: { name: deptName, code: deptCode || null } });
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['admin', 'departments'] });
      setDeptName('');
      setDeptCode('');
    },
  });

  const addSvc = useMutation({
    mutationFn: async () => {
      await apiClient.POST('/api/v1/admin/services', {
        body: { name: svcName, code: svcCode || null, defaultRate: svcRate ? Number(svcRate) : null },
      });
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['admin', 'services'] });
      setSvcName('');
      setSvcCode('');
      setSvcRate('');
    },
  });

  const addFy = useMutation({
    mutationFn: async () => {
      const startYear = Number(fyLabel.split('-')[0]);
      await apiClient.POST('/api/v1/admin/financial-years', {
        body: {
          label: fyLabel,
          startDate: `${startYear}-04-01T00:00:00Z`,
          endDate: `${startYear + 1}-03-31T00:00:00Z`,
          isCurrent: false,
        },
      });
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['admin', 'financial-years'] });
      setFyLabel('');
    },
  });

  return (
    <PermissionGate module="Departments" action="View" showForbiddenScreen>
      <PageHeader title="Firm Master Data" subtitle="Manage Departments, Indian Financial Years (Apr–Mar), and Service Masters." />

      <div className="mb-4 flex gap-2 border-b border-slate-200 pb-2">
        {(['departments', 'fy', 'services'] as const).map((t) => (
          <Button key={t} variant={tab === t ? 'primary' : 'ghost'} size="sm" onClick={() => setTab(t)}>
            {t === 'departments' ? 'Departments' : t === 'fy' ? 'Financial Years' : 'Service Masters'}
          </Button>
        ))}
      </div>

      {tab === 'departments' && (
        <div className="grid gap-6 lg:grid-cols-3">
          <Card className="lg:col-span-2 overflow-hidden">
            <table className="w-full text-left text-sm">
              <thead className="border-b border-slate-200 bg-slate-50 text-xs uppercase text-slate-600">
                <tr>
                  <th className="px-4 py-2.5">Code</th>
                  <th className="px-4 py-2.5">Department</th>
                  <th className="px-4 py-2.5">Status</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {(depts ?? []).map((d) => (
                  <tr key={d.id}>
                    <td className="px-4 py-2.5 font-mono text-xs">{d.code || '—'}</td>
                    <td className="px-4 py-2.5 font-medium text-slate-900">{d.name}</td>
                    <td className="px-4 py-2.5"><StatusBadge status={d.isActive ? 'Active' : 'Inactive'} /></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </Card>

          <Card className="p-5">
            <h3 className="text-sm font-bold text-slate-900 mb-3">Add Department</h3>
            <form onSubmit={(e) => { e.preventDefault(); addDept.mutate(); }} className="space-y-3">
              <div><Label>Name</Label><Input value={deptName} onChange={(e) => setDeptName(e.target.value)} required /></div>
              <div><Label>Code</Label><Input value={deptCode} onChange={(e) => setDeptCode(e.target.value)} /></div>
              <Button type="submit" size="sm" disabled={addDept.isPending}><Plus className="h-3.5 w-3.5" /> Add</Button>
            </form>
          </Card>
        </div>
      )}

      {tab === 'fy' && (
        <div className="grid gap-6 lg:grid-cols-3">
          <Card className="lg:col-span-2 overflow-hidden">
            <table className="w-full text-left text-sm">
              <thead className="border-b border-slate-200 bg-slate-50 text-xs uppercase text-slate-600">
                <tr>
                  <th className="px-4 py-2.5">Financial Year</th>
                  <th className="px-4 py-2.5">Start</th>
                  <th className="px-4 py-2.5">End</th>
                  <th className="px-4 py-2.5">Current</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {(fys ?? []).map((f) => (
                  <tr key={f.id}>
                    <td className="px-4 py-2.5 font-semibold text-slate-900">{formatFinancialYear(f.label)}</td>
                    <td className="px-4 py-2.5">{formatDateIN(f.startDate)}</td>
                    <td className="px-4 py-2.5">{formatDateIN(f.endDate)}</td>
                    <td className="px-4 py-2.5">{f.isCurrent ? <StatusBadge status="Active" label="Current" /> : '—'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </Card>

          <Card className="p-5">
            <h3 className="text-sm font-bold text-slate-900 mb-3">Add Financial Year</h3>
            <form onSubmit={(e) => { e.preventDefault(); addFy.mutate(); }} className="space-y-3">
              <div><Label>Label (e.g. 2027-28)</Label><Input value={fyLabel} onChange={(e) => setFyLabel(e.target.value)} placeholder="2027-28" required /></div>
              <Button type="submit" size="sm" disabled={addFy.isPending}><Plus className="h-3.5 w-3.5" /> Add FY</Button>
            </form>
          </Card>
        </div>
      )}

      {tab === 'services' && (
        <div className="grid gap-6 lg:grid-cols-3">
          <Card className="lg:col-span-2 overflow-hidden">
            <table className="w-full text-left text-sm">
              <thead className="border-b border-slate-200 bg-slate-50 text-xs uppercase text-slate-600">
                <tr>
                  <th className="px-4 py-2.5">Code</th>
                  <th className="px-4 py-2.5">Service</th>
                  <th className="px-4 py-2.5">SAC</th>
                  <th className="px-4 py-2.5 text-right">Default Rate</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {(services ?? []).map((s) => (
                  <tr key={s.id}>
                    <td className="px-4 py-2.5 font-mono text-xs">{s.code || '—'}</td>
                    <td className="px-4 py-2.5 font-medium text-slate-900">{s.name}</td>
                    <td className="px-4 py-2.5 font-mono text-xs">{s.hsnSacCode || '998231'}</td>
                    <td className="px-4 py-2.5 text-right font-mono">{s.defaultRate ? formatINR(s.defaultRate) : '—'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </Card>

          <Card className="p-5">
            <h3 className="text-sm font-bold text-slate-900 mb-3">Add Service</h3>
            <form onSubmit={(e) => { e.preventDefault(); addSvc.mutate(); }} className="space-y-3">
              <div><Label>Service Name</Label><Input value={svcName} onChange={(e) => setSvcName(e.target.value)} required /></div>
              <div><Label>Code</Label><Input value={svcCode} onChange={(e) => setSvcCode(e.target.value)} /></div>
              <div><Label>Default Rate (INR)</Label><Input type="number" value={svcRate} onChange={(e) => setSvcRate(e.target.value)} /></div>
              <Button type="submit" size="sm" disabled={addSvc.isPending}><Plus className="h-3.5 w-3.5" /> Add Service</Button>
            </form>
          </Card>
        </div>
      )}
    </PermissionGate>
  );
};
