import React, { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import type { ColumnDef } from '@tanstack/react-table';
import { KeyRound, Pencil, Plus, Shield, X } from 'lucide-react';
import { apiClient, extractProblemMessage } from '@/api/client';
import type { components } from '@/api/schema';
import { formatDateIN } from '@/lib/format';
import { DataTable } from '@/components/common/DataTable';
import { PageHeader } from '@/components/common/PageHeader';
import { PermissionGate } from '@/components/common/PermissionGate';
import { StatusBadge } from '@/components/common/StatusBadge';
import { AlertBanner, Button, Input, Label, Modal, Select } from '@/components/ui/primitives';

type UserRow = components['schemas']['UserListItemDto'];

export const UsersPage: React.FC = () => {
  const queryClient = useQueryClient();
  const [page, setPage] = useState(1);
  const [search, setSearch] = useState('');
  const [drawerOpen, setDrawerOpen] = useState(false);
  const [scopeUser, setScopeUser] = useState<UserRow | null>(null);
  const [editUser, setEditUser] = useState<UserRow | null>(null);
  const [resetUser, setResetUser] = useState<UserRow | null>(null);
  const [selectedClientIds, setSelectedClientIds] = useState<string[]>([]);
  const [formErr, setFormErr] = useState<string | null>(null);
  const [banner, setBanner] = useState<string | null>(null);

  // Create form state
  const [email, setEmail] = useState('');
  const [fullName, setFullName] = useState('');
  const [password, setPassword] = useState('');
  const [employeeCode, setEmployeeCode] = useState('');
  const [designation, setDesignation] = useState('');
  const [selectedRole, setSelectedRole] = useState('EmployeeArticle');

  // Edit / Reset form state
  const [editEmail, setEditEmail] = useState('');
  const [editName, setEditName] = useState('');
  const [editDesig, setEditDesig] = useState('');
  const [editRole, setEditRole] = useState('EmployeeArticle');
  const [editActive, setEditActive] = useState(true);
  const [newPassword, setNewPassword] = useState('');

  const { data, isLoading } = useQuery({
    queryKey: ['users', page, search],
    queryFn: async () =>
      (await apiClient.GET('/api/v1/users', { params: { query: { page, pageSize: 20, search: search || undefined } } })).data,
  });

  const { data: rolesData } = useQuery({
    queryKey: ['roles'],
    queryFn: async () => (await apiClient.GET('/api/v1/roles')).data,
  });

  const { data: clientsData } = useQuery({
    queryKey: ['clients', 'all-for-scope'],
    queryFn: async () => (await apiClient.GET('/api/v1/clients', { params: { query: { page: 1, pageSize: 200 } } })).data,
    enabled: Boolean(scopeUser),
  });

  const createMutation = useMutation({
    mutationFn: async () => {
      const { data: res, error } = await apiClient.POST('/api/v1/users', {
        body: {
          email,
          fullName,
          password,
          employeeCode: employeeCode || null,
          designation: designation || null,
          roles: [selectedRole],
        },
      });
      if (error) throw error;
      return res;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['users'] });
      setDrawerOpen(false);
      setEmail('');
      setFullName('');
      setPassword('');
      setEmployeeCode('');
      setDesignation('');
      setFormErr(null);
    },
    onError: (err) => setFormErr(extractProblemMessage(err, 'Failed to create user.')),
  });

  const scopeMutation = useMutation({
    mutationFn: async () => {
      if (!scopeUser) return;
      const { error } = await apiClient.PUT('/api/v1/users/{id}/client-scopes', {
        params: { path: { id: scopeUser.id } },
        body: { clientIds: selectedClientIds },
      });
      if (error) throw error;
    },
    onSuccess: () => {
      setBanner('Client scopes updated.');
      setScopeUser(null);
    },
  });

  const updateMutation = useMutation({
    mutationFn: async () => {
      if (!editUser) return;
      const { error } = await apiClient.PUT('/api/v1/users/{id}', {
        params: { path: { id: editUser.id } },
        body: {
          email: editEmail.trim(),
          fullName: editName.trim(),
          designation: editDesig.trim() || null,
          isActive: editActive,
        },
      });
      if (error) throw error;
      if (editRole && !editUser.roles.includes(editRole)) {
        const { error: roleErr } = await apiClient.POST('/api/v1/users/{id}/roles', {
          params: { path: { id: editUser.id } },
          body: { roles: [editRole] },
        });
        if (roleErr) throw roleErr;
      }
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['users'] });
      setBanner(`Updated account for ${editEmail}.`);
      setFormErr(null);
      setEditUser(null);
    },
    onError: (err) => setFormErr(extractProblemMessage(err, 'Failed to update user.')),
  });

  const resetPwMutation = useMutation({
    mutationFn: async () => {
      if (!resetUser) return;
      const { error } = await apiClient.POST('/api/v1/users/{id}/reset-password', {
        params: { path: { id: resetUser.id } },
        body: { newPassword },
      });
      if (error) throw error;
    },
    onSuccess: () => {
      setBanner(`Password updated for ${resetUser?.email}.`);
      setFormErr(null);
      setNewPassword('');
      setResetUser(null);
    },
    onError: (err) => setFormErr(extractProblemMessage(err, 'Failed to reset password.')),
  });

  const openScopeModal = async (u: UserRow) => {
    setScopeUser(u);
    const { data: detail } = await apiClient.GET('/api/v1/users/{id}', { params: { path: { id: u.id } } });
    setSelectedClientIds(detail?.scopedClientIds ?? []);
  };

  const openEditModal = (u: UserRow) => {
    setFormErr(null);
    setEditUser(u);
    setEditEmail(u.email);
    setEditName(u.fullName);
    setEditDesig(u.designation ?? '');
    setEditRole(u.roles[0] ?? 'EmployeeArticle');
    setEditActive(u.isActive);
  };

  const columns: ColumnDef<UserRow, unknown>[] = [
    { accessorKey: 'employeeCode', header: 'Code', cell: ({ row }) => row.original.employeeCode || '—' },
    { accessorKey: 'fullName', header: 'Full Name', cell: ({ row }) => <span className="font-medium text-slate-900">{row.original.fullName}</span> },
    { accessorKey: 'email', header: 'Email' },
    { accessorKey: 'designation', header: 'Designation', cell: ({ row }) => row.original.designation || '—' },
    {
      accessorKey: 'roles',
      header: 'Roles',
      cell: ({ row }) => (
        <div className="flex flex-wrap gap-1">
          {row.original.roles.map((r) => (
            <StatusBadge key={r} status="Prospective" label={r} />
          ))}
        </div>
      ),
    },
    {
      accessorKey: 'isActive',
      header: 'Status',
      cell: ({ row }) => <StatusBadge status={row.original.isActive ? 'Active' : 'Inactive'} />,
    },
    {
      accessorKey: 'lastLoginAt',
      header: 'Last Login',
      cell: ({ row }) => formatDateIN(row.original.lastLoginAt),
    },
    {
      id: 'actions',
      header: 'Actions',
      cell: ({ row }) => (
        <div className="flex items-center gap-1.5">
          <PermissionGate module="Users" action="Edit">
            <Button variant="outline" size="sm" onClick={() => openEditModal(row.original)}>
              <Pencil className="h-3.5 w-3.5" />
              Edit
            </Button>
            <Button
              variant="outline"
              size="sm"
              onClick={() => {
                setFormErr(null);
                setNewPassword('');
                setResetUser(row.original);
              }}
            >
              <KeyRound className="h-3.5 w-3.5" />
              Password
            </Button>
          </PermissionGate>
          <PermissionGate module="Users" action="Assign">
            <Button variant="outline" size="sm" onClick={() => openScopeModal(row.original)}>
              <Shield className="h-3.5 w-3.5" />
              Scope
            </Button>
          </PermissionGate>
        </div>
      ),
    },
  ];

  return (
    <PermissionGate module="Users" action="View" showForbiddenScreen>
      <PageHeader
        title="Users & Client Scopes"
        subtitle="Manage user accounts, role assignments, and Layer-2 client visibility."
        actions={
          <PermissionGate module="Users" action="Create">
            <Button onClick={() => setDrawerOpen(true)}>
              <Plus className="h-4 w-4" />
              New User
            </Button>
          </PermissionGate>
        }
      />

      <div className="mb-4 flex items-center gap-3">
        <Input
          placeholder="Search by name, email, or employee code..."
          value={search}
          onChange={(e) => {
            setSearch(e.target.value);
            setPage(1);
          }}
          className="max-w-sm"
        />
      </div>

      <div className="mb-4">
        <AlertBanner variant="success" message={banner} onDismiss={() => setBanner(null)} />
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

      {/* Create User Drawer */}
      {drawerOpen && (
        <div className="fixed inset-0 z-50 flex justify-end bg-slate-900/40">
          <div className="h-full w-full max-w-md overflow-y-auto bg-white p-6 shadow-2xl">
            <div className="flex items-center justify-between border-b border-slate-200 pb-3 mb-4">
              <h2 className="text-base font-bold text-slate-900">Create New User</h2>
              <button onClick={() => setDrawerOpen(false)} className="text-slate-400 hover:text-slate-700 cursor-pointer">
                <X className="h-5 w-5" />
              </button>
            </div>
            {formErr && <div className="mb-3 rounded bg-rose-50 p-3 text-xs text-rose-700">{formErr}</div>}
            <form
              onSubmit={(e) => {
                e.preventDefault();
                createMutation.mutate();
              }}
              className="space-y-4"
            >
              <div>
                <Label>Full Name</Label>
                <Input value={fullName} onChange={(e) => setFullName(e.target.value)} required />
              </div>
              <div>
                <Label>Email</Label>
                <Input type="email" value={email} onChange={(e) => setEmail(e.target.value)} required />
              </div>
              <div>
                <Label>Initial Password</Label>
                <Input type="password" value={password} onChange={(e) => setPassword(e.target.value)} required />
              </div>
              <div className="grid grid-cols-2 gap-3">
                <div>
                  <Label>Employee Code</Label>
                  <Input value={employeeCode} onChange={(e) => setEmployeeCode(e.target.value)} />
                </div>
                <div>
                  <Label>Designation</Label>
                  <Input value={designation} onChange={(e) => setDesignation(e.target.value)} />
                </div>
              </div>
              <div>
                <Label>Role</Label>
                <Select value={selectedRole} onChange={(e) => setSelectedRole(e.target.value)}>
                  {(rolesData ?? []).map((r) => (
                    <option key={r.id} value={r.name}>
                      {r.name}
                    </option>
                  ))}
                </Select>
              </div>
              <div className="flex justify-end gap-2 pt-3">
                <Button type="button" variant="outline" onClick={() => setDrawerOpen(false)}>
                  Cancel
                </Button>
                <Button type="submit" disabled={createMutation.isPending}>
                  {createMutation.isPending ? 'Saving...' : 'Create User'}
                </Button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Edit User Modal */}
      <Modal open={Boolean(editUser)} onClose={() => setEditUser(null)} title={`Edit User — ${editUser?.fullName ?? ''}`}>
        <AlertBanner variant="error" message={formErr} />
        <form onSubmit={(e) => { e.preventDefault(); updateMutation.mutate(); }} className="space-y-3">
          <div>
            <Label>Work Email</Label>
            <Input type="email" value={editEmail} onChange={(e) => setEditEmail(e.target.value)} required />
          </div>
          <div>
            <Label>Full Name</Label>
            <Input value={editName} onChange={(e) => setEditName(e.target.value)} required />
          </div>
          <div className="grid grid-cols-2 gap-3">
            <div>
              <Label>Designation</Label>
              <Input value={editDesig} onChange={(e) => setEditDesig(e.target.value)} />
            </div>
            <div>
              <Label>Role</Label>
              <Select value={editRole} onChange={(e) => setEditRole(e.target.value)}>
                {(rolesData ?? []).map((r) => (
                  <option key={r.id} value={r.name}>{r.name}</option>
                ))}
              </Select>
            </div>
          </div>
          <label className="flex items-center gap-2 text-xs font-medium text-[#1c1917] cursor-pointer">
            <input type="checkbox" checked={editActive} onChange={(e) => setEditActive(e.target.checked)} className="accent-[#065f46]" />
            Account Active (uncheck to disable sign-in)
          </label>
          <div className="flex justify-end gap-2 pt-2">
            <Button type="button" variant="outline" onClick={() => setEditUser(null)}>Cancel</Button>
            <Button type="submit" disabled={updateMutation.isPending}>
              {updateMutation.isPending ? 'Saving...' : 'Save Changes'}
            </Button>
          </div>
        </form>
      </Modal>

      {/* Admin Reset Password Modal */}
      <Modal
        open={Boolean(resetUser)}
        onClose={() => setResetUser(null)}
        title={`Reset Password — ${resetUser?.fullName ?? ''}`}
        subtitle={`Email: ${resetUser?.email ?? ''}`}
      >
        <AlertBanner variant="error" message={formErr} />
        <form onSubmit={(e) => { e.preventDefault(); resetPwMutation.mutate(); }} className="space-y-3">
          <div>
            <Label>New Password (min 10 chars in Production, upper/lower/digit/symbol)</Label>
            <Input type="password" value={newPassword} onChange={(e) => setNewPassword(e.target.value)} required />
          </div>
          <div className="flex justify-end gap-2 pt-2">
            <Button type="button" variant="outline" onClick={() => setResetUser(null)}>Cancel</Button>
            <Button type="submit" disabled={!newPassword || resetPwMutation.isPending}>
              {resetPwMutation.isPending ? 'Updating...' : 'Update Password'}
            </Button>
          </div>
        </form>
      </Modal>

      {/* Client Scope Modal */}
      {scopeUser && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/40 p-4">
          <div className="w-full max-w-lg rounded-lg border border-slate-200 bg-white p-6 shadow-xl">
            <div className="flex items-center justify-between border-b border-slate-200 pb-3 mb-4">
              <div>
                <h2 className="text-base font-bold text-slate-900">Client Scopes: {scopeUser.fullName}</h2>
                <p className="text-xs text-slate-500">Restrict which clients this staff/article user can access.</p>
              </div>
              <button onClick={() => setScopeUser(null)} className="text-slate-400 hover:text-slate-700 cursor-pointer">
                <X className="h-5 w-5" />
              </button>
            </div>
            <div className="max-h-72 overflow-y-auto space-y-2 border border-slate-200 rounded p-3">
              {(clientsData?.data ?? []).map((c) => {
                const checked = selectedClientIds.includes(c.id);
                return (
                  <label key={c.id} className="flex items-center gap-2 text-sm text-slate-700 cursor-pointer">
                    <input
                      type="checkbox"
                      checked={checked}
                      onChange={() =>
                        setSelectedClientIds((prev) =>
                          checked ? prev.filter((id) => id !== c.id) : [...prev, c.id],
                        )
                      }
                    />
                    <span className="font-medium">{c.name}</span>
                    {c.primaryPan && <span className="text-xs text-slate-400 font-mono">({c.primaryPan})</span>}
                  </label>
                );
              })}
            </div>
            <div className="mt-4 flex justify-end gap-2">
              <Button variant="outline" onClick={() => setScopeUser(null)}>
                Cancel
              </Button>
              <Button onClick={() => scopeMutation.mutate()} disabled={scopeMutation.isPending}>
                Save Client Scopes
              </Button>
            </div>
          </div>
        </div>
      )}
    </PermissionGate>
  );
};
