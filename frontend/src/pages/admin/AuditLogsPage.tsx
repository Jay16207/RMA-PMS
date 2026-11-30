import React, { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import type { ColumnDef } from '@tanstack/react-table';
import { ChevronDown, ChevronRight } from 'lucide-react';
import { apiClient } from '@/api/client';
import type { components } from '@/api/schema';
import { formatDateIN } from '@/lib/format';
import { DataTable } from '@/components/common/DataTable';
import { PageHeader } from '@/components/common/PageHeader';
import { PermissionGate } from '@/components/common/PermissionGate';
import { StatusBadge } from '@/components/common/StatusBadge';
import { Input } from '@/components/ui/primitives';

type AuditRow = components['schemas']['AuditLogDto'];

function safeFormatJson(raw: string | null | undefined, emptyLabel: string): string {
  if (!raw) return emptyLabel;
  try {
    return JSON.stringify(JSON.parse(raw), null, 2);
  } catch {
    return raw;
  }
}

export const AuditLogsPage: React.FC = () => {
  const [page, setPage] = useState(1);
  const [entityType, setEntityType] = useState('');
  const [actorEmail, setActorEmail] = useState('');
  const [expandedId, setExpandedId] = useState<string | null>(null);

  const { data, isLoading } = useQuery({
    queryKey: ['audit-logs', page, entityType, actorEmail],
    queryFn: async () =>
      (
        await apiClient.GET('/api/v1/admin/audit-logs', {
          params: {
            query: {
              page,
              pageSize: 25,
              entityType: entityType || undefined,
              actorEmail: actorEmail || undefined,
            },
          },
        })
      ).data,
  });

  const columns: ColumnDef<AuditRow, unknown>[] = [
    {
      id: 'expand',
      header: '',
      cell: ({ row }) => (
        <button
          type="button"
          onClick={() => setExpandedId((id) => (id === row.original.id ? null : row.original.id))}
          className="text-slate-500 hover:text-slate-900 cursor-pointer"
          aria-label="Inspect diff"
        >
          {expandedId === row.original.id ? <ChevronDown className="h-4 w-4" /> : <ChevronRight className="h-4 w-4" />}
        </button>
      ),
    },
    { accessorKey: 'createdAt', header: 'Date', cell: ({ row }) => formatDateIN(row.original.createdAt) },
    { accessorKey: 'actorEmail', header: 'Actor', cell: ({ row }) => row.original.actorEmail || 'System' },
    { accessorKey: 'action', header: 'Action', cell: ({ row }) => <StatusBadge status="Prospective" label={row.original.action} /> },
    { accessorKey: 'entityType', header: 'Entity' },
    { accessorKey: 'ipAddress', header: 'IP Address', cell: ({ row }) => <span className="font-mono text-xs">{row.original.ipAddress || '—'}</span> },
  ];

  const expandedLog = (data?.data ?? []).find((l) => l.id === expandedId);

  return (
    <PermissionGate module="AuditLogs" action="View" showForbiddenScreen>
      <PageHeader title="Immutable Audit Trail" subtitle="Read-only before/after JSON snapshots captured on every tracked mutation." />

      <div className="mb-4 flex flex-wrap gap-3">
        <Input placeholder="Filter by entity (e.g. Client, Engagement)..." value={entityType} onChange={(e) => setEntityType(e.target.value)} className="max-w-xs" />
        <Input placeholder="Filter by actor email..." value={actorEmail} onChange={(e) => setActorEmail(e.target.value)} className="max-w-xs" />
      </div>

      <DataTable
        columns={columns}
        data={data?.data ?? []}
        total={Number(data?.total ?? 0)}
        page={page}
        pageSize={25}
        onPageChange={setPage}
        isLoading={isLoading}
      />

      {expandedLog && (
        <div className="mt-4 grid gap-4 md:grid-cols-2 rounded-lg border border-slate-200 bg-white p-4">
          <div>
            <h3 className="text-xs font-bold uppercase text-slate-500 mb-2">Before (Old Values)</h3>
            <pre className="max-h-60 overflow-auto rounded bg-slate-950 p-3 text-xs text-slate-200">
              {safeFormatJson(expandedLog.oldValues, '— (Create)')}
            </pre>
          </div>
          <div>
            <h3 className="text-xs font-bold uppercase text-slate-500 mb-2">After (New Values)</h3>
            <pre className="max-h-60 overflow-auto rounded bg-slate-950 p-3 text-xs text-emerald-300">
              {safeFormatJson(expandedLog.newValues, '—')}
            </pre>
          </div>
        </div>
      )}
    </PermissionGate>
  );
};
