import React, { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import type { ColumnDef } from '@tanstack/react-table';
import { Pencil, X } from 'lucide-react';
import { apiClient } from '@/api/client';
import type { components } from '@/api/schema';
import { formatDateIN, formatINR } from '@/lib/format';
import { DataTable } from '@/components/common/DataTable';
import { PageHeader } from '@/components/common/PageHeader';
import { PermissionGate } from '@/components/common/PermissionGate';
import { StatusBadge } from '@/components/common/StatusBadge';
import { Button, Input, Label, Select } from '@/components/ui/primitives';

type EmployeeRow = components['schemas']['EmployeeDto'];
type EmployeeType = components['schemas']['EmployeeType'];

export const EmployeesPage: React.FC = () => {
  const queryClient = useQueryClient();
  const [page, setPage] = useState(1);
  const [search, setSearch] = useState('');
  const [editing, setEditing] = useState<EmployeeRow | null>(null);
  const [dept, setDept] = useState('');
  const [costRate, setCostRate] = useState('');
  const [billRate, setBillRate] = useState('');
  const [skills, setSkills] = useState('');
  const [empType, setEmpType] = useState<EmployeeType>('ArticleAssistant');

  const { data, isLoading } = useQuery({
    queryKey: ['employees', page, search],
    queryFn: async () =>
      (await apiClient.GET('/api/v1/employees', { params: { query: { page, pageSize: 20, search: search || undefined } } })).data,
  });

  const updateMutation = useMutation({
    mutationFn: async () => {
      if (!editing) return;
      await apiClient.PUT('/api/v1/employees/{id}', {
        params: { path: { id: editing.id } },
        body: {
          employeeType: empType,
          department: dept || null,
          hourlyCostRate: costRate ? Number(costRate) : null,
          hourlyBillingRate: billRate ? Number(billRate) : null,
          skills: skills || null,
        },
      });
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['employees'] });
      setEditing(null);
    },
  });

  const openEdit = (row: EmployeeRow) => {
    setEditing(row);
    setEmpType(row.employeeType);
    setDept(row.department ?? '');
    setCostRate(row.hourlyCostRate?.toString() ?? '');
    setBillRate(row.hourlyBillingRate?.toString() ?? '');
    setSkills(row.skills ?? '');
  };

  const columns: ColumnDef<EmployeeRow, unknown>[] = [
    { accessorKey: 'employeeCode', header: 'Code', cell: ({ row }) => row.original.employeeCode || '—' },
    { accessorKey: 'fullName', header: 'Name', cell: ({ row }) => <span className="font-medium text-slate-900">{row.original.fullName}</span> },
    { accessorKey: 'employeeType', header: 'Cadre' },
    { accessorKey: 'department', header: 'Department', cell: ({ row }) => row.original.department || '—' },
    { accessorKey: 'joiningDate', header: 'Joined', cell: ({ row }) => formatDateIN(row.original.joiningDate) },
    {
      accessorKey: 'hourlyCostRate',
      header: 'Cost Rate / hr',
      cell: ({ row }) => (
        <div className="flex items-center gap-1.5">
          <span className="font-mono text-xs">{row.original.hourlyCostRate != null ? formatINR(row.original.hourlyCostRate) : '—'}</span>
          {row.original.isCostRateManagementEstimate && (
            <StatusBadge status="ManagementEstimate" label="Management Estimate" />
          )}
        </div>
      ),
    },
    {
      accessorKey: 'employmentStatus',
      header: 'Status',
      cell: ({ row }) => <StatusBadge status={row.original.employmentStatus} />,
    },
    {
      id: 'actions',
      header: '',
      cell: ({ row }) => (
        <PermissionGate module="Employees" action="Edit">
          <Button variant="ghost" size="sm" onClick={() => openEdit(row.original)}>
            <Pencil className="h-3.5 w-3.5" />
          </Button>
        </PermissionGate>
      ),
    },
  ];

  return (
    <PermissionGate module="Employees" action="View" showForbiddenScreen>
      <PageHeader title="Employee & Article Directory" subtitle="Staff profiles, articleship hierarchy, capacity, and estimated cost rates." />

      <div className="mb-4">
        <Input
          placeholder="Search employee name, code, or department..."
          value={search}
          onChange={(e) => {
            setSearch(e.target.value);
            setPage(1);
          }}
          className="max-w-sm"
        />
      </div>

      <DataTable
        columns={columns}
        data={data?.data ?? []}
        total={Number(data?.total ?? 0)}
        page={page}
        pageSize={20}
        onPageChange={setPage}
        isLoading={isLoading}
      />

      {editing && (
        <div className="fixed inset-0 z-50 flex justify-end bg-slate-900/40">
          <div className="h-full w-full max-w-md bg-white p-6 shadow-2xl overflow-y-auto">
            <div className="flex items-center justify-between border-b border-slate-200 pb-3 mb-4">
              <h2 className="text-base font-bold text-slate-900">Edit Profile: {editing.fullName}</h2>
              <button onClick={() => setEditing(null)} className="text-slate-400 hover:text-slate-700 cursor-pointer"><X className="h-5 w-5" /></button>
            </div>
            <form onSubmit={(e) => { e.preventDefault(); updateMutation.mutate(); }} className="space-y-4">
              <div>
                <Label>Cadre / Type</Label>
                <Select value={empType} onChange={(e) => setEmpType(e.target.value as EmployeeType)}>
                  {['Partner', 'Manager', 'Senior', 'Assistant', 'ArticleAssistant', 'Intern', 'Consultant', 'Admin'].map((t) => (
                    <option key={t} value={t}>{t}</option>
                  ))}
                </Select>
              </div>
              <div><Label>Department</Label><Input value={dept} onChange={(e) => setDept(e.target.value)} /></div>
              <div>
                <div className="flex items-center justify-between mb-1">
                  <Label className="mb-0">Hourly Cost Rate (INR)</Label>
                  <StatusBadge status="ManagementEstimate" label="Management Estimate" />
                </div>
                <Input type="number" step="0.01" value={costRate} onChange={(e) => setCostRate(e.target.value)} />
              </div>
              <div><Label>Hourly Billing Rate (INR)</Label><Input type="number" step="0.01" value={billRate} onChange={(e) => setBillRate(e.target.value)} /></div>
              <div><Label>Skills (comma-separated)</Label><Input value={skills} onChange={(e) => setSkills(e.target.value)} /></div>
              <div className="flex justify-end gap-2 pt-3">
                <Button type="button" variant="outline" onClick={() => setEditing(null)}>Cancel</Button>
                <Button type="submit" disabled={updateMutation.isPending}>Save Changes</Button>
              </div>
            </form>
          </div>
        </div>
      )}
    </PermissionGate>
  );
};
