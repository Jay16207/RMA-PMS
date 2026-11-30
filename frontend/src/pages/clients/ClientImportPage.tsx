import React, { useState } from 'react';
import { Download, FileSpreadsheet, Upload } from 'lucide-react';
import { apiFetch, extractProblemMessage, openApiPath } from '@/api/client';
import type { components } from '@/api/schema';
import { PageHeader } from '@/components/common/PageHeader';
import { PermissionGate } from '@/components/common/PermissionGate';
import { Button, Card } from '@/components/ui/primitives';

type ImportResult = components['schemas']['ClientImportResultDto'];

export const ClientImportPage: React.FC = () => {
  const [file, setFile] = useState<File | null>(null);
  const [result, setResult] = useState<ImportResult | null>(null);
  const [errorMsg, setErrorMsg] = useState<string | null>(null);
  const [uploading, setUploading] = useState(false);

  const handleUpload = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!file) return;
    setUploading(true);
    setErrorMsg(null);
    setResult(null);

    try {
      const formData = new FormData();
      formData.append('file', file);
      const res = await apiFetch('/api/v1/clients/import', {
        method: 'POST',
        body: formData,
      });
      if (!res.ok) {
        const errBody = await res.json().catch(() => null);
        setErrorMsg(extractProblemMessage(errBody, `Import failed (${res.status})`));
        return;
      }
      const json = (await res.json()) as ImportResult;
      setResult(json);
    } catch {
      setErrorMsg('Network error while uploading Excel file.');
    } finally {
      setUploading(false);
    }
  };

  return (
    <PermissionGate module="Clients" action="Create" showForbiddenScreen>
      <PageHeader
        title="Bulk Client Excel Import"
        subtitle="Upload an .xlsx workbook (Columns: Name, ClientType, PAN, GSTIN, Email, City, State, StateCode)."
        actions={
          <Button variant="outline" onClick={() => openApiPath('/api/v1/clients/export')}>
            <Download className="h-4 w-4" />
            Export Current Master (.xlsx)
          </Button>
        }
      />

      <Card className="p-6 max-w-2xl">
        <form onSubmit={handleUpload} className="space-y-4">
          <label className="flex flex-col items-center justify-center rounded-lg border-2 border-dashed border-slate-300 bg-slate-50 p-8 text-center cursor-pointer hover:border-slate-400">
            <FileSpreadsheet className="h-8 w-8 text-slate-400 mb-2" />
            <span className="text-sm font-medium text-slate-700">
              {file ? file.name : 'Choose an .xlsx spreadsheet to validate and import'}
            </span>
            <span className="mt-1 text-xs text-slate-400">Pre-save validation runs atomically; partial invalid batches are rejected.</span>
            <input
              type="file"
              accept=".xlsx"
              className="hidden"
              onChange={(e) => setFile(e.target.files?.[0] ?? null)}
            />
          </label>

          {errorMsg && <div className="rounded border border-rose-200 bg-rose-50 p-3 text-xs text-rose-700">{errorMsg}</div>}

          <Button type="submit" disabled={!file || uploading}>
            <Upload className="h-4 w-4" />
            {uploading ? 'Validating & Importing...' : 'Upload & Validate'}
          </Button>
        </form>
      </Card>

      {result && (
        <Card className="mt-6 p-6">
          <div className="flex flex-wrap gap-6 text-sm mb-4">
            <div><span className="text-slate-500">Total Rows:</span> <strong>{result.totalRows}</strong></div>
            <div><span className="text-emerald-600">Imported:</span> <strong>{result.importedCount}</strong></div>
            <div><span className="text-rose-600">Errors:</span> <strong>{result.errorCount}</strong></div>
          </div>

          {result.errors.length > 0 && (
            <div className="overflow-x-auto rounded border border-rose-200">
              <table className="w-full text-left text-xs">
                <thead className="bg-rose-50 text-rose-800 uppercase">
                  <tr>
                    <th className="px-3 py-2">Row #</th>
                    <th className="px-3 py-2">Client Name</th>
                    <th className="px-3 py-2">PAN</th>
                    <th className="px-3 py-2">Validation Error</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-rose-100">
                  {result.errors.map((err, i) => (
                    <tr key={i}>
                      <td className="px-3 py-2 font-mono">{err.rowNumber}</td>
                      <td className="px-3 py-2">{err.clientName || '—'}</td>
                      <td className="px-3 py-2 font-mono">{err.pan || '—'}</td>
                      <td className="px-3 py-2 text-rose-700 font-medium">{err.error}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </Card>
      )}
    </PermissionGate>
  );
};
