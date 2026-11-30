import React, { useState } from 'react';
import { CheckCircle2, KeyRound, Shield } from 'lucide-react';
import { apiClient, extractProblemMessage } from '@/api/client';
import { useAuth } from '@/contexts/AuthContext';
import { PageHeader } from '@/components/common/PageHeader';
import { StatusBadge } from '@/components/common/StatusBadge';
import { Button, Card, Input, Label } from '@/components/ui/primitives';

export const SecuritySettingsPage: React.FC = () => {
  const { user, refreshAuth } = useAuth();
  const [mfaSetup, setMfaSetup] = useState<{ sharedKey: string; authenticatorUri: string } | null>(null);
  const [totpCode, setTotpCode] = useState('');
  const [mfaMsg, setMfaMsg] = useState<string | null>(null);
  const [mfaErr, setMfaErr] = useState<string | null>(null);

  const [currentPassword, setCurrentPassword] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [pwMsg, setPwMsg] = useState<string | null>(null);
  const [pwErr, setPwErr] = useState<string | null>(null);

  const handleInitMfa = async () => {
    setMfaErr(null);
    const { data, error } = await apiClient.POST('/api/v1/auth/mfa/setup');
    if (error || !data) {
      setMfaErr(extractProblemMessage(error, 'Failed to initialize MFA setup.'));
      return;
    }
    setMfaSetup(data);
  };

  const handleVerifyMfa = async (e: React.FormEvent) => {
    e.preventDefault();
    setMfaErr(null);
    setMfaMsg(null);
    const { error } = await apiClient.POST('/api/v1/auth/mfa/verify', { body: { code: totpCode } });
    if (error) {
      setMfaErr(extractProblemMessage(error, 'Invalid verification code.'));
      return;
    }
    setMfaMsg('TOTP Two-Factor Authentication is now enabled.');
    setMfaSetup(null);
    setTotpCode('');
    await refreshAuth();
  };

  const handleChangePassword = async (e: React.FormEvent) => {
    e.preventDefault();
    setPwMsg(null);
    setPwErr(null);
    const { error } = await apiClient.POST('/api/v1/auth/change-password', {
      body: { currentPassword, newPassword },
    });
    if (error) {
      setPwErr(extractProblemMessage(error, 'Password change failed.'));
      return;
    }
    setPwMsg('Password updated successfully.');
    setCurrentPassword('');
    setNewPassword('');
  };

  return (
    <div>
      <PageHeader title="Security & MFA Settings" subtitle="Manage your TOTP authenticator and account password." />

      <div className="grid gap-6 md:grid-cols-2">
        <Card className="p-6">
          <div className="flex items-center justify-between mb-4">
            <div className="flex items-center gap-2">
              <Shield className="h-5 w-5 text-slate-800" />
              <h2 className="text-base font-semibold text-slate-900">TOTP Multi-Factor Authentication</h2>
            </div>
            <StatusBadge status={user?.twoFactorEnabled ? 'Active' : 'Inactive'} label={user?.twoFactorEnabled ? 'Enabled' : 'Not Enabled'} />
          </div>

          {mfaMsg && (
            <div className="mb-3 flex items-center gap-2 rounded bg-emerald-50 p-3 text-xs text-emerald-700">
              <CheckCircle2 className="h-4 w-4" />
              <span>{mfaMsg}</span>
            </div>
          )}
          {mfaErr && <div className="mb-3 rounded bg-rose-50 p-3 text-xs text-rose-700">{mfaErr}</div>}

          {!mfaSetup ? (
            <div>
              <p className="text-sm text-slate-600 mb-4">
                Use Google Authenticator, Microsoft Authenticator, or 1Password to protect your CA-PMS account.
              </p>
              <Button onClick={handleInitMfa}>
                {user?.twoFactorEnabled ? 'Reconfigure Authenticator' : 'Setup Authenticator'}
              </Button>
            </div>
          ) : (
            <form onSubmit={handleVerifyMfa} className="space-y-4">
              <div className="rounded-md border border-slate-200 bg-slate-50 p-3 text-xs">
                <p className="font-semibold text-slate-700 mb-1">Manual Setup Key:</p>
                <code className="block break-all rounded bg-white p-2 font-mono text-slate-900 border border-slate-200">
                  {mfaSetup.sharedKey}
                </code>
                <p className="mt-2 font-semibold text-slate-700 mb-1">OTPAuth URI:</p>
                <code className="block break-all rounded bg-white p-2 font-mono text-[10px] text-slate-600 border border-slate-200">
                  {mfaSetup.authenticatorUri}
                </code>
              </div>
              <div>
                <Label htmlFor="verify-code">Enter 6-digit code to activate</Label>
                <Input
                  id="verify-code"
                  maxLength={6}
                  value={totpCode}
                  onChange={(e) => setTotpCode(e.target.value)}
                  className="font-mono tracking-widest"
                  required
                />
              </div>
              <Button type="submit">Verify &amp; Enable MFA</Button>
            </form>
          )}
        </Card>

        <Card className="p-6">
          <div className="flex items-center gap-2 mb-4">
            <KeyRound className="h-5 w-5 text-slate-800" />
            <h2 className="text-base font-semibold text-slate-900">Change Password</h2>
          </div>

          {pwMsg && <div className="mb-3 rounded bg-emerald-50 p-3 text-xs text-emerald-700">{pwMsg}</div>}
          {pwErr && <div className="mb-3 rounded bg-rose-50 p-3 text-xs text-rose-700">{pwErr}</div>}

          <form onSubmit={handleChangePassword} className="space-y-4">
            <div>
              <Label htmlFor="curr-pw">Current Password</Label>
              <Input id="curr-pw" type="password" value={currentPassword} onChange={(e) => setCurrentPassword(e.target.value)} required />
            </div>
            <div>
              <Label htmlFor="new-pw">New Password (min 10 chars, upper/lower/digit/symbol)</Label>
              <Input id="new-pw" type="password" value={newPassword} onChange={(e) => setNewPassword(e.target.value)} required />
            </div>
            <Button type="submit">Update Password</Button>
          </form>
        </Card>
      </div>
    </div>
  );
};
