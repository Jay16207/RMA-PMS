import React, { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  CheckCircle2, Download, FileText, FolderOpen, History, Lock, Plus, UploadCloud,
} from 'lucide-react';
import { apiClient, apiJson, downloadFile } from '@/api/client';
import { AlertBanner, Modal } from '@/components/ui/primitives';
import { useAuth } from '@/contexts/AuthContext';
import { formatDateIN } from '@/lib/format';
import { cn } from '@/lib/utils';

type DocTab = 'vault' | 'requests';

interface DocFolder {
  id: string;
  clientId: string;
  clientName: string;
  financialYear: string;
  name: string;
  pathLabel: string;
  documentCount: number;
}

interface DocItem {
  id: string;
  clientId: string;
  clientName: string;
  folderId?: string | null;
  folderName?: string | null;
  financialYear: string;
  title: string;
  originalFileName: string;
  classification: string;
  currentVersionNo: number;
  fileExtension: string;
  fileSizeBytes: number;
  sha256Hash: string;
  uploadedByName: string;
  isConfidential: boolean;
  updatedAt: string;
}

interface DocVersion {
  id: string;
  versionNo: number;
  originalFileName: string;
  fileSizeBytes: number;
  sha256Hash: string;
  uploadedByName: string;
  changeNote?: string | null;
  createdAt: string;
}

interface DocRequest {
  id: string;
  clientId: string;
  clientName: string;
  title: string;
  description?: string | null;
  requestedFromEmail?: string | null;
  dueDate?: string | null;
  status: string;
  requestedByName: string;
}

const CLASSIFICATIONS: Record<string, { label: string; style: string }> = {
  ClientProvided: { label: 'Client Provided', style: 'bg-sky-50 text-sky-800 border-sky-200' },
  WorkingPaper: { label: 'Working Paper', style: 'bg-stone-100 text-stone-700 border-stone-200' },
  DraftReport: { label: 'Draft Report', style: 'bg-amber-50 text-amber-800 border-amber-200' },
  UnderReview: { label: 'Under Review', style: 'bg-indigo-50 text-indigo-700 border-indigo-200' },
  ApprovedFinal: { label: 'Approved Final', style: 'bg-emerald-50 text-emerald-700 border-emerald-200' },
  FiledAcknowledgement: { label: 'Filed Acknowledgement', style: 'bg-purple-50 text-purple-800 border-purple-200' },
};

export const DocumentsPage: React.FC = () => {
  const { hasPermission, selectedFy } = useAuth();
  const qc = useQueryClient();
  const canCreate = hasPermission('Documents', 'Create');

  const [tab, setTab] = useState<DocTab>('vault');
  const [selectedFolderId, setSelectedFolderId] = useState<string>('');
  const [selectedClass, setSelectedClass] = useState<string>('');
  const [banner, setBanner] = useState<string | null>(null);
  const [errorMsg, setErrorMsg] = useState<string | null>(null);

  // Upload state
  const [uploadOpen, setUploadOpen] = useState(false);
  const [upClientId, setUpClientId] = useState('');
  const [upFolderId, setUpFolderId] = useState('');
  const [upTitle, setUpTitle] = useState('');
  const [upClass, setUpClass] = useState('WorkingPaper');
  const [upConf, setUpConf] = useState(false);
  const [upFile, setUpFile] = useState<File | null>(null);

  // Versions drawer & New Version modal
  const [versionDoc, setVersionDoc] = useState<DocItem | null>(null);
  const [newVerDoc, setNewVerDoc] = useState<DocItem | null>(null);
  const [newVerFile, setNewVerFile] = useState<File | null>(null);
  const [newVerNote, setNewVerNote] = useState('');

  // New Folder modal
  const [folderOpen, setFolderOpen] = useState(false);
  const [flClientId, setFlClientId] = useState('');
  const [flName, setFlName] = useState('');

  // Request modal
  const [reqOpen, setReqOpen] = useState(false);
  const [reqClientId, setReqClientId] = useState('');
  const [reqTitle, setReqTitle] = useState('');
  const [reqDesc, setReqDesc] = useState('');

  const foldersQuery = useQuery({
    queryKey: ['doc-folders', selectedFy],
    queryFn: () =>
      apiJson<DocFolder[]>(
        `/api/v1/documents/folders?financialYear=${encodeURIComponent(selectedFy)}`,
        {},
        'Failed to load folders',
      ),
  });

  const docsQuery = useQuery({
    queryKey: ['doc-items', selectedFolderId, selectedClass, selectedFy],
    queryFn: () => {
      const p = new URLSearchParams({ financialYear: selectedFy });
      if (selectedFolderId) p.set('folderId', selectedFolderId);
      if (selectedClass) p.set('classification', selectedClass);
      return apiJson<DocItem[]>(`/api/v1/documents?${p.toString()}`, {}, 'Failed to load documents');
    },
  });

  const requestsQuery = useQuery({
    queryKey: ['doc-requests'],
    queryFn: () => apiJson<DocRequest[]>('/api/v1/documents/requests', {}, 'Failed to load requests'),
  });

  const versionsQuery = useQuery({
    queryKey: ['doc-versions', versionDoc?.id],
    enabled: !!versionDoc,
    queryFn: () => apiJson<DocVersion[]>(`/api/v1/documents/${versionDoc!.id}/versions`, {}, 'Failed to load versions'),
  });

  const clientsQuery = useQuery({
    queryKey: ['clients-mini-docs'],
    queryFn: async () => {
      const { data } = await apiClient.GET('/api/v1/clients', { params: { query: { page: 1, pageSize: 100 } } });
      return data?.data ?? [];
    },
  });

  const uploadMutation = useMutation({
    mutationFn: () => {
      if (!upFile) throw new Error('Please choose a file to upload.');
      const form = new FormData();
      form.append('clientId', upClientId);
      if (upFolderId) form.append('folderId', upFolderId);
      form.append('financialYear', selectedFy);
      form.append('title', upTitle || upFile.name);
      form.append('classification', upClass);
      form.append('isConfidential', String(upConf));
      form.append('file', upFile);
      return apiJson('/api/v1/documents/upload', { method: 'POST', body: form }, 'Upload failed');
    },
    onSuccess: () => {
      setBanner('Document stored securely in Vault with SHA-256 verification.');
      setErrorMsg(null);
      setUploadOpen(false);
      setUpFile(null);
      setUpTitle('');
      qc.invalidateQueries({ queryKey: ['doc-items'] });
      qc.invalidateQueries({ queryKey: ['doc-folders'] });
    },
    onError: (e: Error) => setErrorMsg(e.message),
  });

  const createFolderMutation = useMutation({
    mutationFn: () =>
      apiJson('/api/v1/documents/folders', {
        method: 'POST',
        body: JSON.stringify({ clientId: flClientId, financialYear: selectedFy, name: flName }),
      }),
    onSuccess: () => {
      setBanner('Document folder created.');
      setFolderOpen(false);
      setFlName('');
      qc.invalidateQueries({ queryKey: ['doc-folders'] });
    },
    onError: (e: Error) => setErrorMsg(e.message),
  });

  const uploadVersionMutation = useMutation({
    mutationFn: () => {
      if (!newVerDoc || !newVerFile) throw new Error('Choose a file for the new version.');
      const form = new FormData();
      if (newVerNote) form.append('changeNote', newVerNote);
      form.append('file', newVerFile);
      return apiJson<DocVersion>(`/api/v1/documents/${newVerDoc.id}/versions`, { method: 'POST', body: form });
    },
    onSuccess: (v) => {
      setBanner(`Uploaded version v${v.versionNo} cleanly.`);
      setNewVerDoc(null);
      setNewVerFile(null);
      setNewVerNote('');
      qc.invalidateQueries({ queryKey: ['doc-items'] });
      qc.invalidateQueries({ queryKey: ['doc-versions'] });
    },
    onError: (e: Error) => setErrorMsg(e.message),
  });

  const requestMutation = useMutation({
    mutationFn: () =>
      apiJson('/api/v1/documents/requests', {
        method: 'POST',
        body: JSON.stringify({ clientId: reqClientId, title: reqTitle, description: reqDesc }),
      }, 'Failed to create request'),
    onSuccess: () => {
      setBanner('Client document request created.');
      setReqOpen(false);
      setReqTitle('');
      setReqDesc('');
      qc.invalidateQueries({ queryKey: ['doc-requests'] });
    },
  });

  const markRequestReceived = async (id: string) => {
    await apiJson(`/api/v1/documents/requests/${id}`, {
      method: 'PATCH',
      body: JSON.stringify({ status: 'Received' }),
    });
    qc.invalidateQueries({ queryKey: ['doc-requests'] });
  };

  const handleDownload = (doc: DocItem) => {
    downloadFile(`/api/v1/documents/${doc.id}/download`, doc.originalFileName).catch(() =>
      setErrorMsg('Download denied or file missing.'),
    );
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <h1 className="font-serif text-3xl font-semibold tracking-tight text-[#1c1917]">
            Controlled Document Vault
          </h1>
          <p className="mt-1 text-sm text-[#57534e]">
            Permission-checked document repository stored outside web root with SHA-256 integrity, version history &amp; client requests.
          </p>
        </div>
        {canCreate && (
          <div className="flex items-center gap-2">
            <button
              type="button"
              onClick={() => {
                setReqClientId(clientsQuery.data?.[0]?.id ?? '');
                setReqOpen(true);
              }}
              className="inline-flex items-center gap-1.5 rounded-lg border border-[#d6d3d1] bg-white px-3.5 py-2 text-xs font-semibold text-[#1c1917] hover:bg-[#faf8f5] cursor-pointer"
            >
              <Plus className="h-3.5 w-3.5" />
              Request Document
            </button>
            <button
              type="button"
              onClick={() => {
                setUpClientId(clientsQuery.data?.[0]?.id ?? '');
                setUpFolderId(selectedFolderId);
                setUploadOpen(true);
              }}
              className="inline-flex items-center gap-1.5 rounded-lg bg-[#065f46] px-4 py-2 text-xs font-semibold text-white hover:bg-[#064e3b] cursor-pointer"
            >
              <UploadCloud className="h-3.5 w-3.5" />
              Upload to Vault
            </button>
          </div>
        )}
      </div>

      <AlertBanner variant="success" message={banner} onDismiss={() => setBanner(null)} />
      <AlertBanner variant="error" message={errorMsg} onDismiss={() => setErrorMsg(null)} />

      <div className="flex items-center gap-1 rounded-xl border border-[#e7e5e4] bg-white p-2 w-fit">
        <button
          type="button"
          onClick={() => setTab('vault')}
          className={cn('rounded-lg px-3 py-1.5 text-xs font-semibold cursor-pointer', tab === 'vault' ? 'bg-[#065f46] text-white' : 'text-[#57534e]')}
        >
          Vault Browser &amp; Files
        </button>
        <button
          type="button"
          onClick={() => setTab('requests')}
          className={cn('rounded-lg px-3 py-1.5 text-xs font-semibold cursor-pointer', tab === 'requests' ? 'bg-[#065f46] text-white' : 'text-[#57534e]')}
        >
          Pending Client Requests ({(requestsQuery.data ?? []).filter((r) => r.status !== 'Received').length})
        </button>
      </div>

      {tab === 'vault' && (
        <div className="grid grid-cols-1 gap-5 lg:grid-cols-12">
          {/* Folder Tree */}
          <div className="rounded-xl border border-[#e7e5e4] bg-white p-4 lg:col-span-3 space-y-2 h-fit">
            <div className="flex items-center justify-between">
              <div className="text-[11px] font-semibold uppercase tracking-wider text-[#78716c]">Client → FY Folders</div>
              {canCreate && (
                <button
                  type="button"
                  onClick={() => {
                    setFlClientId(clientsQuery.data?.[0]?.id ?? '');
                    setFolderOpen(true);
                  }}
                  className="inline-flex items-center gap-1 text-[11px] font-semibold text-[#065f46] hover:underline cursor-pointer"
                >
                  <Plus className="h-3 w-3" /> Folder
                </button>
              )}
            </div>
            <button
              type="button"
              onClick={() => setSelectedFolderId('')}
              className={cn(
                'flex w-full items-center justify-between rounded-lg px-3 py-2 text-xs font-medium cursor-pointer',
                selectedFolderId === '' ? 'bg-[#ecfdf5] text-[#065f46] font-semibold' : 'text-[#57534e] hover:bg-[#faf8f5]',
              )}
            >
              <span className="flex items-center gap-2"><FolderOpen className="h-3.5 w-3.5" /> All Vault Files</span>
            </button>
            {(foldersQuery.data ?? []).map((fl) => (
              <button
                key={fl.id}
                type="button"
                onClick={() => setSelectedFolderId(fl.id)}
                className={cn(
                  'flex w-full items-center justify-between rounded-lg px-3 py-2 text-left text-xs cursor-pointer',
                  selectedFolderId === fl.id ? 'bg-[#ecfdf5] text-[#065f46] font-semibold' : 'text-[#57534e] hover:bg-[#faf8f5]',
                )}
              >
                <span className="truncate">{fl.clientName} • {fl.name}</span>
                <span className="ml-2 rounded-full bg-stone-100 px-1.5 py-0.5 font-mono text-[10px]">{fl.documentCount}</span>
              </button>
            ))}

            <div className="pt-3 border-t border-[#e7e5e4]">
              <label className="block text-[11px] font-semibold uppercase tracking-wider text-[#78716c]">Classification Filter</label>
              <select
                value={selectedClass}
                onChange={(e) => setSelectedClass(e.target.value)}
                className="mt-1.5 h-8 w-full rounded-md border border-[#d6d3d1] bg-white px-2 text-xs"
              >
                <option value="">All 6 Classifications</option>
                {Object.entries(CLASSIFICATIONS).map(([k, v]) => (
                  <option key={k} value={k}>{v.label}</option>
                ))}
              </select>
            </div>
          </div>

          {/* Document List */}
          <div className="rounded-xl border border-[#e7e5e4] bg-white lg:col-span-9 overflow-x-auto">
            {(docsQuery.data ?? []).length === 0 ? (
              <div className="p-10 text-center text-xs text-[#78716c]">
                No documents uploaded in this view yet. Click &ldquo;Upload to Vault&rdquo; to store encrypted/hashed audit or client files.
              </div>
            ) : (
              <table className="min-w-full divide-y divide-[#e7e5e4] text-left text-xs">
                <thead className="bg-[#faf8f5] text-[11px] uppercase tracking-wider text-[#78716c]">
                  <tr>
                    <th className="px-4 py-3">Document Title</th>
                    <th className="px-4 py-3">Client</th>
                    <th className="px-4 py-3">Classification</th>
                    <th className="px-4 py-3">Ver</th>
                    <th className="px-4 py-3">Uploaded</th>
                    <th className="px-4 py-3 text-right">Actions</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[#f5f5f4]">
                  {(docsQuery.data ?? []).map((doc) => {
                    const meta = CLASSIFICATIONS[doc.classification] ?? CLASSIFICATIONS.WorkingPaper;
                    return (
                      <tr key={doc.id} className="hover:bg-[#faf8f5]/70">
                        <td className="px-4 py-3">
                          <div className="flex items-center gap-1.5 font-medium text-[#1c1917]">
                            <FileText className="h-3.5 w-3.5 text-[#065f46]" />
                            {doc.title}
                            {doc.isConfidential && <Lock className="h-3 w-3 text-amber-700" />}
                          </div>
                          <div className="font-mono text-[10px] text-[#78716c]">
                            {doc.originalFileName} • SHA256: {doc.sha256Hash.slice(0, 12)}…
                          </div>
                        </td>
                        <td className="px-4 py-3 text-[#57534e]">{doc.clientName}</td>
                        <td className="px-4 py-3">
                          <span className={cn('inline-flex rounded-full border px-2 py-0.5 text-[10px] font-semibold', meta.style)}>
                            {meta.label}
                          </span>
                        </td>
                        <td className="px-4 py-3 font-mono font-semibold text-[#065f46]">v{doc.currentVersionNo}</td>
                        <td className="px-4 py-3 text-[#57534e]">
                          {doc.uploadedByName}
                          <div className="text-[10px]">{formatDateIN(doc.updatedAt)}</div>
                        </td>
                        <td className="px-4 py-3 text-right space-x-1.5 whitespace-nowrap">
                          {hasPermission('Documents', 'Edit') && (
                            <button
                              type="button"
                              onClick={() => setNewVerDoc(doc)}
                              className="inline-flex items-center gap-1 rounded-md border border-[#d6d3d1] px-2 py-1 text-[11px] font-medium hover:bg-[#faf8f5] cursor-pointer"
                            >
                              + v{doc.currentVersionNo + 1}
                            </button>
                          )}
                          <button
                            type="button"
                            onClick={() => setVersionDoc(doc)}
                            className="inline-flex items-center gap-1 rounded-md border border-[#d6d3d1] px-2 py-1 text-[11px] font-medium hover:bg-[#faf8f5] cursor-pointer"
                          >
                            <History className="h-3 w-3" /> Versions
                          </button>
                          <button
                            type="button"
                            onClick={() => handleDownload(doc)}
                            className="inline-flex items-center gap-1 rounded-md bg-[#065f46] px-2.5 py-1 text-[11px] font-semibold text-white hover:bg-[#064e3b] cursor-pointer"
                          >
                            <Download className="h-3 w-3" /> Download
                          </button>
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            )}
          </div>
        </div>
      )}

      {tab === 'requests' && (
        <div className="rounded-xl border border-[#e7e5e4] bg-white overflow-x-auto">
          <table className="min-w-full divide-y divide-[#e7e5e4] text-left text-xs">
            <thead className="bg-[#faf8f5] text-[11px] uppercase text-[#78716c]">
              <tr>
                <th className="px-4 py-3">Client</th>
                <th className="px-4 py-3">Requested Item</th>
                <th className="px-4 py-3">Contact Email</th>
                <th className="px-4 py-3">Status</th>
                <th className="px-4 py-3 text-right">Action</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-[#f5f5f4]">
              {(requestsQuery.data ?? []).map((req) => (
                <tr key={req.id}>
                  <td className="px-4 py-3 font-medium">{req.clientName}</td>
                  <td className="px-4 py-3">
                    <div className="font-medium text-[#1c1917]">{req.title}</div>
                    {req.description && <div className="text-[11px] text-[#78716c]">{req.description}</div>}
                  </td>
                  <td className="px-4 py-3 font-mono text-[11px]">{req.requestedFromEmail || '—'}</td>
                  <td className="px-4 py-3">
                    <span className={cn('rounded-full px-2 py-0.5 text-[11px] font-semibold', req.status === 'Received' ? 'bg-emerald-50 text-emerald-700' : 'bg-amber-50 text-amber-800')}>
                      {req.status}
                    </span>
                  </td>
                  <td className="px-4 py-3 text-right">
                    {req.status !== 'Received' && (
                      <button
                        type="button"
                        onClick={() => markRequestReceived(req.id)}
                        className="inline-flex items-center gap-1 rounded-md border border-[#065f46]/30 bg-[#ecfdf5] px-2.5 py-1 text-[11px] font-semibold text-[#065f46] cursor-pointer"
                      >
                        <CheckCircle2 className="h-3 w-3" /> Mark Received
                      </button>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      {/* New Folder Modal */}
      <Modal open={folderOpen} onClose={() => setFolderOpen(false)} title="Create Vault Folder">
        <div>
          <label className="block font-medium text-[#57534e]">Client</label>
          <select value={flClientId} onChange={(e) => setFlClientId(e.target.value)} className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2">
            {(clientsQuery.data ?? []).map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
          </select>
        </div>
        <div>
          <label className="block font-medium text-[#57534e]">Folder Name (FY {selectedFy})</label>
          <input value={flName} onChange={(e) => setFlName(e.target.value)} placeholder="e.g. Tax Audit 44AB Working Papers" className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2.5" />
        </div>
        <div className="flex justify-end gap-2 pt-2">
          <button type="button" onClick={() => setFolderOpen(false)} className="rounded-lg border border-[#d6d3d1] px-3 py-1.5 font-medium cursor-pointer">Cancel</button>
          <button type="button" disabled={!flName.trim() || createFolderMutation.isPending} onClick={() => createFolderMutation.mutate()} className="rounded-lg bg-[#065f46] px-4 py-1.5 font-semibold text-white disabled:opacity-50 cursor-pointer">Create Folder</button>
        </div>
      </Modal>

      {/* Upload New Version Modal */}
      <Modal
        open={Boolean(newVerDoc)}
        onClose={() => setNewVerDoc(null)}
        title={`Upload Version v${(newVerDoc?.currentVersionNo ?? 0) + 1} — ${newVerDoc?.title ?? ''}`}
      >
        <div>
          <label className="block font-medium text-[#57534e]">Change Note</label>
          <input value={newVerNote} onChange={(e) => setNewVerNote(e.target.value)} placeholder="Updated schedules after partner review" className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2.5" />
        </div>
        <div>
          <label className="block font-medium text-[#57534e]">Replacement File</label>
          <input type="file" onChange={(e) => setNewVerFile(e.target.files?.[0] ?? null)} className="mt-1 block w-full text-xs" />
        </div>
        <div className="flex justify-end gap-2 pt-2">
          <button type="button" onClick={() => setNewVerDoc(null)} className="rounded-lg border border-[#d6d3d1] px-3 py-1.5 font-medium cursor-pointer">Cancel</button>
          <button type="button" disabled={!newVerFile || uploadVersionMutation.isPending} onClick={() => uploadVersionMutation.mutate()} className="rounded-lg bg-[#065f46] px-4 py-1.5 font-semibold text-white disabled:opacity-50 cursor-pointer">Upload Version</button>
        </div>
      </Modal>

      {/* Upload Modal */}
      <Modal open={uploadOpen} onClose={() => setUploadOpen(false)} title="Upload Document to Vault">
        <div>
          <label className="block font-medium text-[#57534e]">Client</label>
          <select value={upClientId} onChange={(e) => setUpClientId(e.target.value)} className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2">
            {(clientsQuery.data ?? []).map((c) => (
              <option key={c.id} value={c.id}>{c.name}</option>
            ))}
          </select>
        </div>
        <div>
          <label className="block font-medium text-[#57534e]">Document Title</label>
          <input value={upTitle} onChange={(e) => setUpTitle(e.target.value)} placeholder="e.g. Form 3CD Signed Draft" className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2.5" />
        </div>
        <div className="grid grid-cols-2 gap-3">
          <div>
            <label className="block font-medium text-[#57534e]">Classification</label>
            <select value={upClass} onChange={(e) => setUpClass(e.target.value)} className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2">
              {Object.entries(CLASSIFICATIONS).map(([k, v]) => (
                <option key={k} value={k}>{v.label}</option>
              ))}
            </select>
          </div>
          <div className="flex items-end pb-2">
            <label className="inline-flex items-center gap-2 font-medium text-[#1c1917] cursor-pointer">
              <input type="checkbox" checked={upConf} onChange={(e) => setUpConf(e.target.checked)} className="accent-[#065f46]" />
              Confidential Access
            </label>
          </div>
        </div>
        <div>
          <label className="block font-medium text-[#57534e]">File (PDF, Excel, Word, PNG/JPG — max 25 MB)</label>
          <input type="file" onChange={(e) => setUpFile(e.target.files?.[0] ?? null)} className="mt-1 block w-full text-xs" />
        </div>
        <div className="flex justify-end gap-2 pt-2">
          <button type="button" onClick={() => setUploadOpen(false)} className="rounded-lg border border-[#d6d3d1] px-3 py-1.5 font-medium cursor-pointer">Cancel</button>
          <button type="button" disabled={!upFile || uploadMutation.isPending} onClick={() => uploadMutation.mutate()} className="rounded-lg bg-[#065f46] px-4 py-1.5 font-semibold text-white disabled:opacity-50 cursor-pointer">
            {uploadMutation.isPending ? 'Uploading...' : 'Upload Securely'}
          </button>
        </div>
      </Modal>

      {/* Version History Modal */}
      <Modal open={Boolean(versionDoc)} onClose={() => setVersionDoc(null)} title={`Version History — ${versionDoc?.title ?? ''}`} maxWidthClass="max-w-lg">
        <div className="divide-y divide-[#f5f5f4]">
          {(versionsQuery.data ?? []).map((v) => (
            <div key={v.id} className="py-2.5 flex items-center justify-between">
              <div>
                <div className="font-semibold text-[#065f46]">Version v{v.versionNo} — {v.originalFileName}</div>
                <div className="text-[11px] text-[#57534e]">{v.uploadedByName} • {formatDateIN(v.createdAt)} • {v.changeNote || 'No note'}</div>
                <div className="font-mono text-[10px] text-[#78716c]">SHA-256: {v.sha256Hash}</div>
              </div>
            </div>
          ))}
        </div>
      </Modal>

      {/* Create Document Request Modal */}
      <Modal open={reqOpen} onClose={() => setReqOpen(false)} title="Request Pending Document from Client">
        <div>
          <label className="block font-medium text-[#57534e]">Client</label>
          <select value={reqClientId} onChange={(e) => setReqClientId(e.target.value)} className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2">
            {(clientsQuery.data ?? []).map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
          </select>
        </div>
        <div>
          <label className="block font-medium text-[#57534e]">Document Needed</label>
          <input value={reqTitle} onChange={(e) => setReqTitle(e.target.value)} placeholder="e.g. GSTR-2B Excel & Bank Statement" className="mt-1 h-9 w-full rounded-md border border-[#d6d3d1] px-2.5" />
        </div>
        <div>
          <label className="block font-medium text-[#57534e]">Instructions / Notes</label>
          <textarea value={reqDesc} onChange={(e) => setReqDesc(e.target.value)} rows={2} className="mt-1 w-full rounded-md border border-[#d6d3d1] p-2" />
        </div>
        <div className="flex justify-end gap-2 pt-2">
          <button type="button" onClick={() => setReqOpen(false)} className="rounded-lg border border-[#d6d3d1] px-3 py-1.5 font-medium cursor-pointer">Cancel</button>
          <button type="button" disabled={!reqTitle.trim()} onClick={() => requestMutation.mutate()} className="rounded-lg bg-[#065f46] px-4 py-1.5 font-semibold text-white cursor-pointer">Send Request</button>
        </div>
      </Modal>
    </div>
  );
};
