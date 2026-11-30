import React, { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import type { ColumnDef } from '@tanstack/react-table';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { z } from 'zod';
import { Plus, Upload, X } from 'lucide-react';
import { apiClient, extractProblemMessage } from '@/api/client';
import type { components } from '@/api/schema';
import { formatDateIN, isValidGstin, isValidPan } from '@/lib/format';
import { DataTable } from '@/components/common/DataTable';
import { PageHeader } from '@/components/common/PageHeader';
import { PermissionGate } from '@/components/common/PermissionGate';
import { StatusBadge } from '@/components/common/StatusBadge';
import { Button, Input, Label, Select } from '@/components/ui/primitives';

type ClientRow = components['schemas']['ClientListItemDto'];
type ClientStatus = components['schemas']['ClientStatus'];
type ClientType = components['schemas']['ClientType'];

export const clientCreateSchema = z.object({
  name: z.string().min(2, 'Client name is required'),
  clientType: z.enum([
    'Individual', 'HUF', 'PartnershipFirm', 'LLP',
    'PrivateLimitedCompany', 'PublicLimitedCompany',
    'Trust', 'Society', 'AOP_BOI', 'Government', 'Other',
  ]),
  clientCode: z.string().optional(),
  pan: z
    .string()
    .optional()
    .refine((v) => !v || isValidPan(v), 'PAN must match AAAAA9999A'),
  gstin: z
    .string()
    .optional()
    .refine((v) => !v || isValidGstin(v), 'GSTIN must be 15 valid characters'),
  primaryContactName: z.string().optional(),
  primaryContactEmail: z.string().email('Invalid email').optional().or(z.literal('')),
  city: z.string().optional(),
  state: z.string().optional(),
  stateCode: z.string().optional(),
});

type ClientCreateValues = z.infer<typeof clientCreateSchema>;

export const ClientsListPage: React.FC = () => {
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const [page, setPage] = useState(1);
  const [search, setSearch] = useState('');
  const [statusFilter, setStatusFilter] = useState<string>('');
  const [typeFilter, setTypeFilter] = useState<string>('');
  const [drawerOpen, setDrawerOpen] = useState(false);
  const [apiError, setApiError] = useState<string | null>(null);

  const { data, isLoading } = useQuery({
    queryKey: ['clients', page, search, statusFilter, typeFilter],
    queryFn: async () =>
      (
        await apiClient.GET('/api/v1/clients', {
          params: {
            query: {
              page,
              pageSize: 20,
              search: search || undefined,
              status: (statusFilter || undefined) as ClientStatus | undefined,
              clientType: (typeFilter || undefined) as ClientType | undefined,
            },
          },
        })
      ).data,
  });

  const {
    register,
    handleSubmit,
    reset,
    formState: { errors, isSubmitting },
  } = useForm<ClientCreateValues>({
    resolver: zodResolver(clientCreateSchema),
    defaultValues: { clientType: 'PrivateLimitedCompany' },
  });

  const createMutation = useMutation({
    mutationFn: async (vals: ClientCreateValues) => {
      const { data: created, error } = await apiClient.POST('/api/v1/clients', {
        body: {
          name: vals.name,
          clientType: vals.clientType,
          clientCode: vals.clientCode || null,
          pan: vals.pan ? vals.pan.toUpperCase() : null,
          gstin: vals.gstin ? vals.gstin.toUpperCase() : null,
          primaryContactName: vals.primaryContactName || null,
          primaryContactEmail: vals.primaryContactEmail || null,
          city: vals.city || null,
          state: vals.state || null,
          stateCode: vals.stateCode || null,
        },
      });
      if (error) throw error;
      return created;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['clients'] });
      setDrawerOpen(false);
      setApiError(null);
      reset();
    },
    onError: (err) => setApiError(extractProblemMessage(err, 'Failed to create client.')),
  });

  const handleExport = () => {
    window.open('/api/v1/clients/export', '_blank', 'noopener');
  };

  const columns: ColumnDef<ClientRow, unknown>[] = [
    { accessorKey: 'clientCode', header: 'Code', cell: ({ row }) => <span className="font-mono text-xs">{row.original.clientCode || '—'}</span> },
    {
      accessorKey: 'name',
      header: 'Client Name',
      cell: ({ row }) => <span className="font-semibold text-slate-900">{row.original.name}</span>,
    },
    { accessorKey: 'clientType', header: 'Entity Type' },
    { accessorKey: 'primaryPan', header: 'PAN', cell: ({ row }) => <span className="font-mono text-xs">{row.original.primaryPan || '—'}</span> },
    { accessorKey: 'primaryGstin', header: 'Primary GSTIN', cell: ({ row }) => <span className="font-mono text-xs">{row.original.primaryGstin || '—'}</span> },
    { accessorKey: 'city', header: 'City', cell: ({ row }) => row.original.city || '—' },
    { accessorKey: 'assignedPartnerName', header: 'Partner', cell: ({ row }) => row.original.assignedPartnerName || '—' },
    { accessorKey: 'status', header: 'Status', cell: ({ row }) => <StatusBadge status={row.original.status} /> },
    { accessorKey: 'createdAt', header: 'Onboarded', cell: ({ row }) => formatDateIN(row.original.createdAt) },
  ];

  return (
    <PermissionGate module="Clients" action="View" showForbiddenScreen>
      <PageHeader
        title="Client Master"
        subtitle="Manage legal entities, statutory identifiers (PAN/TAN/GSTIN/CIN), and team assignments."
        actions={
          <>
            <PermissionGate module="Clients" action="Create">
              <Button variant="outline" onClick={() => navigate('/clients/import')}>
                <Upload className="h-4 w-4" />
                Bulk Import
              </Button>
              <Button onClick={() => setDrawerOpen(true)}>
                <Plus className="h-4 w-4" />
                New Client
              </Button>
            </PermissionGate>
          </>
        }
      />

      <div className="mb-4 flex flex-wrap gap-3">
        <Input
          placeholder="Search name, code, PAN, GSTIN, or email..."
          value={search}
          onChange={(e) => {
            setSearch(e.target.value);
            setPage(1);
          }}
          className="max-w-sm"
        />
        <Select
          value={typeFilter}
          onChange={(e) => {
            setTypeFilter(e.target.value);
            setPage(1);
          }}
          className="max-w-xs"
        >
          <option value="">All Entity Types</option>
          {['Individual', 'HUF', 'PartnershipFirm', 'LLP', 'PrivateLimitedCompany', 'PublicLimitedCompany', 'Trust'].map((t) => (
            <option key={t} value={t}>{t}</option>
          ))}
        </Select>
        <Select
          value={statusFilter}
          onChange={(e) => {
            setStatusFilter(e.target.value);
            setPage(1);
          }}
          className="max-w-44"
        >
          <option value="">All Statuses</option>
          {['Active', 'Inactive', 'OnHold', 'Closed', 'Prospective'].map((s) => (
            <option key={s} value={s}>{s}</option>
          ))}
        </Select>
      </div>

      <DataTable
        columns={columns}
        data={data?.data ?? []}
        total={Number(data?.total ?? 0)}
        page={page}
        pageSize={20}
        onPageChange={setPage}
        isLoading={isLoading}
        onExport={handleExport}
        onRowClick={(row) => navigate(`/clients/${row.id}`)}
      />

      {/* Create Client Drawer */}
      {drawerOpen && (
        <div className="fixed inset-0 z-50 flex justify-end bg-slate-900/40">
          <div className="h-full w-full max-w-lg overflow-y-auto bg-white p-6 shadow-2xl">
            <div className="flex items-center justify-between border-b border-slate-200 pb-3 mb-4">
              <h2 className="text-base font-bold text-slate-900">Onboard New Client</h2>
              <button onClick={() => setDrawerOpen(false)} className="text-slate-400 hover:text-slate-700 cursor-pointer"><X className="h-5 w-5" /></button>
            </div>

            {apiError && <div className="mb-3 rounded bg-rose-50 p-3 text-xs text-rose-700">{apiError}</div>}

            <form onSubmit={handleSubmit((vals) => createMutation.mutate(vals))} className="space-y-4">
              <div>
                <Label>Legal Name *</Label>
                <Input {...register('name')} placeholder="e.g. Aarav Precision Engineering Pvt Ltd" />
                {errors.name && <p className="mt-1 text-xs text-rose-600">{errors.name.message}</p>}
              </div>

              <div className="grid grid-cols-2 gap-3">
                <div>
                  <Label>Entity Type *</Label>
                  <Select {...register('clientType')}>
                    {['PrivateLimitedCompany', 'PublicLimitedCompany', 'LLP', 'PartnershipFirm', 'Individual', 'HUF', 'Trust', 'Society', 'AOP_BOI', 'Government', 'Other'].map((t) => (
                      <option key={t} value={t}>{t}</option>
                    ))}
                  </Select>
                </div>
                <div>
                  <Label>Client Code</Label>
                  <Input {...register('clientCode')} placeholder="CL-011" />
                </div>
              </div>

              <div className="grid grid-cols-2 gap-3">
                <div>
                  <Label>PAN (Duplicate Checked)</Label>
                  <Input {...register('pan')} placeholder="AAACT0001A" className="font-mono uppercase" />
                  {errors.pan && <p className="mt-1 text-xs text-rose-600">{errors.pan.message}</p>}
                </div>
                <div>
                  <Label>Primary GSTIN</Label>
                  <Input {...register('gstin')} placeholder="24AAACT0001A1Z5" className="font-mono uppercase" />
                  {errors.gstin && <p className="mt-1 text-xs text-rose-600">{errors.gstin.message}</p>}
                </div>
              </div>

              <div className="grid grid-cols-2 gap-3">
                <div><Label>Contact Name</Label><Input {...register('primaryContactName')} /></div>
                <div>
                  <Label>Contact Email</Label>
                  <Input type="email" {...register('primaryContactEmail')} />
                  {errors.primaryContactEmail && <p className="mt-1 text-xs text-rose-600">{errors.primaryContactEmail.message}</p>}
                </div>
              </div>

              <div className="grid grid-cols-3 gap-3">
                <div><Label>City</Label><Input {...register('city')} /></div>
                <div><Label>State</Label><Input {...register('state')} /></div>
                <div><Label>State Code</Label><Input {...register('stateCode')} placeholder="24" maxLength={2} /></div>
              </div>

              <div className="flex justify-end gap-2 pt-3">
                <Button type="button" variant="outline" onClick={() => setDrawerOpen(false)}>Cancel</Button>
                <Button type="submit" disabled={isSubmitting || createMutation.isPending}>
                  {createMutation.isPending ? 'Creating...' : 'Create Client'}
                </Button>
              </div>
            </form>
          </div>
        </div>
      )}
    </PermissionGate>
  );
};
