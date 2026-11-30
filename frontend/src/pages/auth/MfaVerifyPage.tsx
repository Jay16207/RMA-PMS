import React, { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { KeyRound } from 'lucide-react';
import { apiClient, extractProblemMessage } from '@/api/client';
import { useAuth } from '@/contexts/AuthContext';
import { Button, Card, Input, Label } from '@/components/ui/primitives';

export const MfaVerifyPage: React.FC = () => {
  const navigate = useNavigate();
  const { refreshAuth } = useAuth();
  const [code, setCode] = useState('');
  const [errorMsg, setErrorMsg] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  const handleVerify = async (e: React.FormEvent) => {
    e.preventDefault();
    setErrorMsg(null);
    setSubmitting(true);
    const { error } = await apiClient.POST('/api/v1/auth/mfa/verify', {
      body: { code },
    });
    setSubmitting(false);

    if (error) {
      setErrorMsg(extractProblemMessage(error, 'Invalid authenticator code.'));
      return;
    }

    await refreshAuth();
    navigate('/');
  };

  return (
    <div className="flex min-h-screen items-center justify-center bg-[#faf8f5] p-4">
      <Card className="w-full max-w-md p-8">
        <div className="mb-5 flex items-center gap-3">
          <KeyRound className="h-6 w-6 text-[#065f46]" />
          <div>
            <h1 className="font-serif text-xl font-semibold text-[#1c1917]">Two-Factor Verification</h1>
            <p className="text-xs text-[#57534e]">Enter the 6-digit code from your authenticator app.</p>
          </div>
        </div>

        {errorMsg && (
          <div className="mb-4 rounded-md border border-rose-200 bg-rose-50 p-3 text-xs text-rose-700">{errorMsg}</div>
        )}

        <form onSubmit={handleVerify} className="space-y-4">
          <div>
            <Label htmlFor="mfa-code">Authenticator Code</Label>
            <Input
              id="mfa-code"
              inputMode="numeric"
              maxLength={6}
              placeholder="000000"
              value={code}
              onChange={(e) => setCode(e.target.value)}
              className="text-center font-mono text-lg tracking-widest"
              required
            />
          </div>
          <Button type="submit" className="w-full" disabled={submitting || code.length < 6}>
            {submitting ? 'Verifying...' : 'Verify & Continue'}
          </Button>
        </form>
      </Card>
    </div>
  );
};
