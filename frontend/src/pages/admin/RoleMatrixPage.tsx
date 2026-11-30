import React, { useEffect, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Save } from 'lucide-react';
import { apiClient } from '@/api/client';
import type { RbacAction, RbacModule } from '@/contexts/AuthContext';
import { ConfirmActionDialog } from '@/components/common/ConfirmActionDialog';
import { PageHeader } from '@/components/common/PageHeader';
import { PermissionGate } from '@/components/common/PermissionGate';
import { Button, Card, Select } from '@/components/ui/primitives';

const MODULES: RbacModule[] = [
  'Dashboard', 'Users', 'Roles', 'Clients', 'Engagements', 'Tasks',
  'Compliance', 'Documents', 'Invoices', 'CreditNotes', 'DebitNotes',
  'Receipts', 'WriteOffs', 'Employees', 'Timesheets', 'Reports',
  'AuditLogs', 'FirmSettings', 'Departments', 'FinancialYears', 'ServiceMaster',
];

const ACTIONS: RbacAction[] = [
  'View', 'Create', 'Edit', 'Delete', 'Approve', 'Export', 'Assign', 'Cancel', 'Reopen',
];

export const RoleMatrixPage: React.FC = () => {
  const queryClient = useQueryClient();
  const [selectedRoleId, setSelectedRoleId] = useState<string>('');
  const [matrix, setMatrix] = useState<Set<string>>(new Set());
  const [confirmOpen, setConfirmOpen] = useState(false);
  const [savedBanner, setSavedBanner] = useState(false);

  const { data: roles } = useQuery({
    queryKey: ['roles'],
    queryFn: async () => (await apiClient.GET('/api/v1/roles')).data ?? [],
  });

  useEffect(() => {
    if (roles && roles.length > 0 && !selectedRoleId) {
      setSelectedRoleId(roles[0].id);
    }
  }, [roles, selectedRoleId]);

  const { data: perms } = useQuery({
    queryKey: ['role-perms', selectedRoleId],
    queryFn: async () =>
      (await apiClient.GET('/api/v1/roles/{id}/permissions', { params: { path: { id: selectedRoleId } } })).data ?? [],
    enabled: Boolean(selectedRoleId),
  });

  useEffect(() => {
    const next = new Set<string>();
    for (const p of perms ?? []) {
      if (p.isAllowed) next.add(`${p.module}:${p.action}`);
    }
    setMatrix(next);
  }, [perms]);

  const saveMutation = useMutation({
    mutationFn: async () => {
      const entries = Array.from(matrix).map((key) => {
        const [module, action] = key.split(':') as [RbacModule, RbacAction];
        return { module, action, isAllowed: true };
      });
      await apiClient.PUT('/api/v1/roles/{id}/permissions', {
        params: { path: { id: selectedRoleId } },
        body: { permissions: entries },
      });
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['role-perms', selectedRoleId] });
      setConfirmOpen(false);
      setSavedBanner(true);
      setTimeout(() => setSavedBanner(false), 3000);
    },
  });

  const toggle = (mod: RbacModule, act: RbacAction) => {
    const key = `${mod}:${act}`;
    setMatrix((prev) => {
      const next = new Set(prev);
      if (next.has(key)) next.delete(key);
      else next.add(key);
      return next;
    });
  };

  return (
    <PermissionGate module="Roles" action="View" showForbiddenScreen>
      <PageHeader
        title="Role & Permission Matrix"
        subtitle="Configure Layer-1 (Module × Action) permissions per system or custom role."
        actions={
          <PermissionGate module="Roles" action="Edit">
            <Button onClick={() => setConfirmOpen(true)} disabled={!selectedRoleId}>
              <Save className="h-4 w-4" />
              Save Matrix
            </Button>
          </PermissionGate>
        }
      />

      {savedBanner && (
        <div className="mb-4 rounded-md border border-emerald-200 bg-emerald-50 p-3 text-xs font-medium text-emerald-800">
          Permissions matrix updated and recorded in audit log.
        </div>
      )}

      <div className="mb-4 flex items-center gap-3">
        <span className="text-sm font-medium text-slate-700">Selected Role:</span>
        <Select value={selectedRoleId} onChange={(e) => setSelectedRoleId(e.target.value)} className="max-w-xs">
          {(roles ?? []).map((r) => (
            <option key={r.id} value={r.id}>
              {r.name}
            </option>
          ))}
        </Select>
      </div>

      <Card className="overflow-x-auto">
        <table className="w-full text-left text-xs">
          <thead className="border-b border-slate-200 bg-slate-50 uppercase text-slate-600">
            <tr>
              <th className="px-4 py-3 font-semibold">Module</th>
              {ACTIONS.map((a) => (
                <th key={a} className="px-3 py-3 text-center font-semibold">
                  {a}
                </th>
              ))}
            </tr>
          </thead>
          <tbody className="divide-y divide-slate-100">
            {MODULES.map((mod) => (
              <tr key={mod} className="hover:bg-slate-50/70">
                <td className="px-4 py-2.5 font-medium text-slate-900">{mod}</td>
                {ACTIONS.map((act) => {
                  const checked = matrix.has(`${mod}:${act}`);
                  return (
                    <td key={act} className="px-3 py-2.5 text-center">
                      <input
                        type="checkbox"
                        aria-label={`${mod} ${act}`}
                        checked={checked}
                        onChange={() => toggle(mod, act)}
                        className="h-4 w-4 accent-slate-900 cursor-pointer"
                      />
                    </td>
                  );
                })}
              </tr>
            ))}
          </tbody>
        </table>
      </Card>

      <ConfirmActionDialog
        open={confirmOpen}
        title="Save Permission Matrix?"
        description="Updating module permissions will immediately affect all users assigned to this role and will be logged in the immutable audit trail."
        confirmLabel="Save Permissions"
        isPending={saveMutation.isPending}
        onConfirm={() => saveMutation.mutate()}
        onCancel={() => setConfirmOpen(false)}
      />
    </PermissionGate>
  );
};
