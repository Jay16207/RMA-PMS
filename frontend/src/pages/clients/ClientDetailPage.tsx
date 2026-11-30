import React, { useState } from 'react';
import { useParams, useNavigate } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ArrowLeft, CheckCircle2, Lock, Plus } from 'lucide-react';
import { apiClient, extractProblemMessage } from '@/api/client';
import type { components } from '@/api/schema';
import { useAuth } from '@/contexts/AuthContext';
import { formatDateIN, formatFinancialYear, formatINR } from '@/lib/format';
import { PageHeader } from '@/components/common/PageHeader';
import { PermissionGate } from '@/components/common/PermissionGate';
import { StatusBadge } from '@/components/common/StatusBadge';
import { Button, Card, Input, Label, Select, Skeleton } from '@/components/ui/primitives';

type IdentifierType = components['schemas']['IdentifierType'];
type EngagementType = components['schemas']['EngagementType'];

export const ClientDetailPage: React.FC = () => {
  const { id = '' } = useParams();
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const { user, selectedFy } = useAuth();
  const [tab, setTab] = useState<'overview' | 'gst' | 'branches' | 'engagements' | 'notes'>('overview');
  const [errMsg, setErrMsg] = useState<string | null>(null);

  // Add Identifier form
  const [idType, setIdType] = useState<IdentifierType>('TAN');
  const [idVal, setIdVal] = useState('');
  const [gstinVal, setGstinVal] = useState('');
  const [gstState, setGstState] = useState('');

  // Branch/Contact/Note forms
  const [branchName, setBranchName] = useState('');
  const [branchGstin, setBranchGstin] = useState('');
  const [contactName, setContactName] = useState('');
  const [contactEmail, setContactEmail] = useState('');
  const [noteContent, setNoteContent] = useState('');

  // Engagement form
  const [engName, setEngName] = useState('');
  const [engType, setEngType] = useState<EngagementType>('StatutoryAudit');
  const [feeAmount, setFeeAmount] = useState('');

  const { data: client, isLoading } = useQuery({
    queryKey: ['client', id],
    queryFn: async () => (await apiClient.GET('/api/v1/clients/{id}', { params: { path: { id } } })).data,
    enabled: Boolean(id),
  });

  const { data: engagements } = useQuery({
    queryKey: ['engagements', id],
    queryFn: async () =>
      (await apiClient.GET('/api/v1/engagements', { params: { query: { clientId: id, page: 1, pageSize: 50 } } })).data,
    enabled: Boolean(id) && tab === 'engagements',
  });

  const addIdentifier = useMutation({
    mutationFn: async (payload: { identifierType: IdentifierType; value: string; stateCode?: string }) => {
      const { error } = await apiClient.POST('/api/v1/clients/{id}/identifiers', {
        params: { path: { id } },
        body: { identifierType: payload.identifierType, value: payload.value, stateCode: payload.stateCode || null, isPrimary: false },
      });
      if (error) throw error;
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['client', id] });
      setIdVal('');
      setGstinVal('');
      setErrMsg(null);
    },
    onError: (e) => setErrMsg(extractProblemMessage(e)),
  });

  const addBranch = useMutation({
    mutationFn: async () => {
      await apiClient.POST('/api/v1/clients/{id}/branches', {
        params: { path: { id } },
        body: { name: branchName, gstin: branchGstin || null },
      });
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['client', id] });
      setBranchName('');
      setBranchGstin('');
    },
  });

  const addContact = useMutation({
    mutationFn: async () => {
      await apiClient.POST('/api/v1/clients/{id}/contacts', {
        params: { path: { id } },
        body: { name: contactName, email: contactEmail || null, isPrimary: false },
      });
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['client', id] });
      setContactName('');
      setContactEmail('');
    },
  });

  const addNote = useMutation({
    mutationFn: async () => {
      await apiClient.POST('/api/v1/clients/{id}/notes', {
        params: { path: { id } },
        body: { content: noteContent, isPinned: false },
      });
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['client', id] });
      setNoteContent('');
    },
  });

  const createEngagement = useMutation({
    mutationFn: async () => {
      const { data: eng, error } = await apiClient.POST('/api/v1/engagements', {
        body: { clientId: id, name: engName, engagementType: engType, financialYear: selectedFy },
      });
      if (error || !eng) throw error;
      if (feeAmount) {
        await apiClient.POST('/api/v1/engagements/{id}/fee-arrangements', {
          params: { path: { id: eng.id } },
          body: { feeType: 'Fixed', totalAmount: Number(feeAmount), billingFrequency: 'OnCompletion' },
        });
      }
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['engagements', id] });
      setEngName('');
      setFeeAmount('');
    },
  });

  const approveFee = useMutation({
    mutationFn: async (feeId: string) => {
      const { error } = await apiClient.PUT('/api/v1/engagements/fee-arrangements/{feeId}/approve', {
        params: { path: { feeId } },
      });
      if (error) throw error;
    },
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['engagements', id] }),
    onError: (e) => setErrMsg(extractProblemMessage(e)),
  });

  if (isLoading) return <Skeleton className="h-64 w-full" />;
  if (!client) return <div className="p-8 text-center text-sm text-slate-500">Client not found or inaccessible.</div>;

  const gstIds = client.identifiers.filter((i) => i.identifierType === 'GSTIN');

  return (
    <div>
      <PageHeader
        title={client.name}
        subtitle={`${client.clientType} • Code: ${client.clientCode || '—'} • ${client.city || ''}, ${client.state || ''}`}
        actions={
          <div className="flex items-center gap-2">
            <StatusBadge status={client.status} />
            <Button variant="outline" size="sm" onClick={() => navigate('/clients')}>
              <ArrowLeft className="h-3.5 w-3.5" />
              All Clients
            </Button>
          </div>
        }
      />

      {errMsg && <div className="mb-4 rounded border border-rose-200 bg-rose-50 p-3 text-xs text-rose-700">{errMsg}</div>}

      <div className="mb-5 flex flex-wrap gap-2 border-b border-slate-200 pb-2">
        {[
          { key: 'overview', label: 'Overview & Statutory IDs' },
          { key: 'gst', label: `GST Registrations (${gstIds.length})` },
          { key: 'branches', label: `Branches & Contacts (${client.branches.length + client.contacts.length})` },
          { key: 'engagements', label: 'Engagements & Fees' },
          { key: 'notes', label: `Onboarding & Notes (${client.notes.length})` },
        ].map((t) => (
          <Button
            key={t.key}
            variant={tab === t.key ? 'primary' : 'ghost'}
            size="sm"
            onClick={() => setTab(t.key as typeof tab)}
          >
            {t.label}
          </Button>
        ))}
      </div>

      {tab === 'overview' && (
        <div className="grid gap-6 lg:grid-cols-2">
          <Card className="p-5">
            <h3 className="text-sm font-bold text-slate-900 mb-3">Entity & Contact Summary</h3>
            <dl className="grid grid-cols-2 gap-y-2.5 text-sm">
              <dt className="text-slate-500">Primary Contact</dt><dd className="font-medium">{client.primaryContactName || '—'}</dd>
              <dt className="text-slate-500">Email</dt><dd>{client.primaryContactEmail || '—'}</dd>
              <dt className="text-slate-500">Phone</dt><dd>{client.primaryContactPhone || '—'}</dd>
              <dt className="text-slate-500">State / Code</dt><dd>{client.state || '—'} ({client.stateCode || '—'})</dd>
              <dt className="text-slate-500">Onboarded</dt><dd>{formatDateIN(client.onboardedAt)}</dd>
            </dl>
          </Card>

          <Card className="p-5">
            <h3 className="text-sm font-bold text-slate-900 mb-3">Statutory Identifiers</h3>
            <div className="space-y-2 mb-4">
              {client.identifiers.map((ident) => (
                <div key={ident.id} className="flex items-center justify-between rounded border border-slate-200 px-3 py-2 text-xs">
                  <span className="font-semibold text-slate-700">{ident.identifierType}</span>
                  <span className="font-mono font-bold text-slate-900">{ident.value}</span>
                </div>
              ))}
            </div>
            <PermissionGate module="Clients" action="Edit">
              <form
                onSubmit={(e) => {
                  e.preventDefault();
                  addIdentifier.mutate({ identifierType: idType, value: idVal });
                }}
                className="flex gap-2"
              >
                <Select value={idType} onChange={(e) => setIdType(e.target.value as IdentifierType)} className="w-32">
                  {['PAN', 'TAN', 'CIN', 'LLPIN', 'UdyamRegistration'].map((t) => (
                    <option key={t} value={t}>{t}</option>
                  ))}
                </Select>
                <Input value={idVal} onChange={(e) => setIdVal(e.target.value)} placeholder="Enter ID value" className="font-mono uppercase" required />
                <Button type="submit" size="sm"><Plus className="h-3.5 w-3.5" /> Add</Button>
              </form>
            </PermissionGate>
          </Card>
        </div>
      )}

      {tab === 'gst' && (
        <Card className="p-5">
          <h3 className="text-sm font-bold text-slate-900 mb-3">GSTIN Registrations</h3>
          <div className="space-y-2 mb-4">
            {gstIds.length === 0 ? (
              <p className="text-xs text-slate-500">No GSTINs registered for this client.</p>
            ) : (
              gstIds.map((g) => (
                <div key={g.id} className="flex items-center justify-between rounded border border-slate-200 px-4 py-2.5 text-sm">
                  <span className="font-mono font-semibold text-slate-900">{g.value}</span>
                  <span className="text-xs text-slate-500">State Code: {g.stateCode || g.value.slice(0, 2)}</span>
                </div>
              ))
            )}
          </div>
          <PermissionGate module="Clients" action="Edit">
            <form
              onSubmit={(e) => {
                e.preventDefault();
                addIdentifier.mutate({ identifierType: 'GSTIN', value: gstinVal, stateCode: gstState });
              }}
              className="flex flex-wrap gap-2 max-w-lg"
            >
              <Input value={gstinVal} onChange={(e) => setGstinVal(e.target.value)} placeholder="15-char GSTIN" className="font-mono uppercase flex-1" required />
              <Input value={gstState} onChange={(e) => setGstState(e.target.value)} placeholder="State Code (24)" maxLength={2} className="w-32" />
              <Button type="submit" size="sm">Add GSTIN</Button>
            </form>
          </PermissionGate>
        </Card>
      )}

      {tab === 'branches' && (
        <div className="grid gap-6 md:grid-cols-2">
          <Card className="p-5">
            <h3 className="text-sm font-bold text-slate-900 mb-3">Client Branches</h3>
            <ul className="space-y-2 mb-4 text-sm">
              {client.branches.map((b) => (
                <li key={b.id} className="rounded border border-slate-200 p-2.5 flex justify-between">
                  <span className="font-medium">{b.name}</span>
                  <span className="font-mono text-xs text-slate-500">{b.gstin || 'No GSTIN'}</span>
                </li>
              ))}
            </ul>
            <PermissionGate module="Clients" action="Edit">
              <form onSubmit={(e) => { e.preventDefault(); addBranch.mutate(); }} className="flex gap-2">
                <Input value={branchName} onChange={(e) => setBranchName(e.target.value)} placeholder="Branch name" required />
                <Input value={branchGstin} onChange={(e) => setBranchGstin(e.target.value)} placeholder="GSTIN (opt)" className="font-mono" />
                <Button type="submit" size="sm">Add</Button>
              </form>
            </PermissionGate>
          </Card>

          <Card className="p-5">
            <h3 className="text-sm font-bold text-slate-900 mb-3">Contacts</h3>
            <ul className="space-y-2 mb-4 text-sm">
              {client.contacts.map((c) => (
                <li key={c.id} className="rounded border border-slate-200 p-2.5 flex justify-between">
                  <span className="font-medium">{c.name}</span>
                  <span className="text-xs text-slate-500">{c.email || c.phone || '—'}</span>
                </li>
              ))}
            </ul>
            <PermissionGate module="Clients" action="Edit">
              <form onSubmit={(e) => { e.preventDefault(); addContact.mutate(); }} className="flex gap-2">
                <Input value={contactName} onChange={(e) => setContactName(e.target.value)} placeholder="Contact name" required />
                <Input value={contactEmail} onChange={(e) => setContactEmail(e.target.value)} placeholder="Email" type="email" />
                <Button type="submit" size="sm">Add</Button>
              </form>
            </PermissionGate>
          </Card>
        </div>
      )}

      {tab === 'engagements' && (
        <div className="space-y-6">
          <div className="grid gap-4 lg:grid-cols-2">
            {(engagements?.data ?? []).map((eng) => (
              <Card key={eng.id} className="p-5">
                <div className="flex items-start justify-between">
                  <div>
                    <h4 className="font-bold text-slate-900">{eng.name}</h4>
                    <p className="text-xs text-slate-500">
                      {eng.engagementType} • {formatFinancialYear(eng.financialYear)}
                    </p>
                  </div>
                  <StatusBadge status={eng.status} />
                </div>

                <div className="mt-4 space-y-2 border-t border-slate-100 pt-3">
                  <span className="text-xs font-semibold uppercase text-slate-500">Fee Arrangements</span>
                  {eng.feeArrangements.map((fee) => {
                    const isSelfMaker = user?.id === fee.createdBy;
                    return (
                      <div key={fee.id} className="flex items-center justify-between rounded bg-slate-50 px-3 py-2 text-xs">
                        <div>
                          <span className="font-semibold">{fee.feeType}</span>:{' '}
                          <span className="font-mono font-bold text-slate-900">{formatINR(fee.totalAmount)}</span>
                        </div>
                        {fee.isApproved ? (
                          <span className="inline-flex items-center gap-1 text-emerald-700 font-medium">
                            <CheckCircle2 className="h-3.5 w-3.5" /> Approved
                          </span>
                        ) : (
                          <PermissionGate module="Engagements" action="Approve">
                            <Button
                              size="sm"
                              variant="outline"
                              disabled={isSelfMaker || approveFee.isPending}
                              title={isSelfMaker ? 'Segregation of duties: preparer cannot approve own record' : 'Approve fee arrangement'}
                              onClick={() => approveFee.mutate(fee.id)}
                            >
                              {isSelfMaker && <Lock className="h-3 w-3 text-amber-600" />}
                              Approve
                            </Button>
                          </PermissionGate>
                        )}
                      </div>
                    );
                  })}
                </div>
              </Card>
            ))}
          </div>

          <PermissionGate module="Engagements" action="Create">
            <Card className="p-5 max-w-xl">
              <h4 className="text-sm font-bold text-slate-900 mb-3">Create Engagement ({formatFinancialYear(selectedFy)})</h4>
              <form onSubmit={(e) => { e.preventDefault(); createEngagement.mutate(); }} className="space-y-3">
                <div><Label>Engagement Title</Label><Input value={engName} onChange={(e) => setEngName(e.target.value)} placeholder="Tax Audit FY 2026-27" required /></div>
                <div className="grid grid-cols-2 gap-3">
                  <div>
                    <Label>Type</Label>
                    <Select value={engType} onChange={(e) => setEngType(e.target.value as EngagementType)}>
                      {['StatutoryAudit', 'TaxAudit', 'InternalAudit', 'ITRFiling', 'GSTCompliance', 'TDSCompliance', 'ROCFiling', 'Advisory'].map((t) => (
                        <option key={t} value={t}>{t}</option>
                      ))}
                    </Select>
                  </div>
                  <div><Label>Fixed Fee (INR)</Label><Input type="number" value={feeAmount} onChange={(e) => setFeeAmount(e.target.value)} placeholder="45000" /></div>
                </div>
                <Button type="submit" size="sm" disabled={createEngagement.isPending}>Create Engagement</Button>
              </form>
            </Card>
          </PermissionGate>
        </div>
      )}

      {tab === 'notes' && (
        <Card className="p-5 max-w-2xl">
          <h3 className="text-sm font-bold text-slate-900 mb-3">Internal Notes &amp; Onboarding Remarks</h3>
          <div className="space-y-3 mb-4">
            {client.notes.map((n) => (
              <div key={n.id} className="rounded border border-slate-200 bg-slate-50 p-3 text-sm">
                <p className="text-slate-800">{n.content}</p>
                <span className="mt-1 block text-[11px] text-slate-400">{formatDateIN(n.createdAt)}</span>
              </div>
            ))}
          </div>
          <PermissionGate module="Clients" action="Edit">
            <form onSubmit={(e) => { e.preventDefault(); addNote.mutate(); }} className="flex gap-2">
              <Input value={noteContent} onChange={(e) => setNoteContent(e.target.value)} placeholder="Add internal note..." required />
              <Button type="submit" size="sm">Post</Button>
            </form>
          </PermissionGate>
        </Card>
      )}
    </div>
  );
};
