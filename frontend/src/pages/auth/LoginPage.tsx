import React, { useState } from 'react';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { z } from 'zod';
import { useNavigate } from 'react-router-dom';
import { useQueryClient } from '@tanstack/react-query';
import { Lock, ShieldCheck, Users } from 'lucide-react';
import { apiClient, extractProblemMessage } from '@/api/client';
import { useAuth } from '@/contexts/AuthContext';
import { Button, Card, Input, Label } from '@/components/ui/primitives';

export const loginSchema = z.object({
  email: z.string().trim().email('Enter a valid email address'),
  password: z.string().min(1, 'Password is required'),
});

type LoginFormValues = z.infer<typeof loginSchema>;

const DEMO_PROFILES = [
  { role: 'Principal (Admin)', name: 'Ronak', email: 'ronak@rma-demo.example', pass: 'Ronak@123' },
  { role: 'Manager (Assign Only)', name: 'Mihir', email: 'mihir@rma-demo.example', pass: 'Mihir@123' },
  { role: 'Article Assistant', name: 'Jay', email: 'jay@rma-demo.example', pass: 'Jay@123' },
  { role: 'Article Assistant', name: 'Dharm', email: 'dharm@rma-demo.example', pass: 'Dharm@123' },
  { role: 'Article Assistant', name: 'Radhe', email: 'radhe@rma-demo.example', pass: 'Radhe@123' },
  { role: 'Article Assistant', name: 'Bhavy', email: 'bhavy@rma-demo.example', pass: 'Bhavy@123' },
  { role: 'Accountant', name: 'Parth', email: 'parth@rma-demo.example', pass: 'Parth@123' },
] as const;

export const LoginPage: React.FC = () => {
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const { refreshAuth } = useAuth();
  const [errorMsg, setErrorMsg] = useState<string | null>(null);
  const [isLockedOut, setIsLockedOut] = useState(false);

  const {
    register,
    handleSubmit,
    setValue,
    formState: { errors, isSubmitting },
  } = useForm<LoginFormValues>({
    resolver: zodResolver(loginSchema),
  });

  const selectDemoProfile = (email: string, pass: string) => {
    setValue('email', email, { shouldValidate: true });
    setValue('password', pass, { shouldValidate: true });
    setErrorMsg(null);
  };

  const onSubmit = async (values: LoginFormValues) => {
    setErrorMsg(null);
    setIsLockedOut(false);

    const { data, error, response } = await apiClient.POST('/api/v1/auth/login', {
      body: {
        email: values.email.trim(),
        password: values.password.trim(),
      },
    });

    if (response.status === 423) {
      setIsLockedOut(true);
      setErrorMsg(extractProblemMessage(error, 'Account locked for 15 minutes due to repeated failed attempts.'));
      return;
    }

    if (error || !data) {
      setErrorMsg(extractProblemMessage(error, 'Invalid email or password.'));
      return;
    }

    if (data.requiresTwoFactor) {
      navigate('/mfa-verify', { state: { email: values.email } });
      return;
    }

    if (data.user) {
      queryClient.setQueryData(['auth', 'me'], data.user);
    }
    await refreshAuth();
    navigate('/');
  };

  return (
    <div className="flex min-h-screen items-center justify-center bg-[#faf8f5] p-4">
      <Card className="w-full max-w-lg border-[#e7e5e4] bg-white p-8 shadow-sm">
        <div className="mb-6 flex items-center gap-3">
          <div className="flex h-11 w-11 items-center justify-center rounded-lg bg-[#065f46] text-white">
            <ShieldCheck className="h-6 w-6" />
          </div>
          <div>
            <h1 className="font-serif text-2xl font-semibold text-[#1c1917]">CA-PMS Sign In</h1>
            <p className="text-xs text-[#57534e]">Principal&apos;s Desk • Chartered Accountancy Practice Suite</p>
          </div>
        </div>

        {errorMsg && (
          <div
            role="alert"
            className={`mb-4 rounded-md border p-3 text-xs font-medium ${
              isLockedOut
                ? 'border-rose-300 bg-rose-50 text-rose-800'
                : 'border-amber-300 bg-amber-50 text-amber-800'
            }`}
          >
            <div className="flex items-center gap-2">
              <Lock className="h-4 w-4 shrink-0" />
              <span>{errorMsg}</span>
            </div>
          </div>
        )}

        <form onSubmit={handleSubmit(onSubmit)} className="space-y-4" noValidate>
          <div>
            <Label htmlFor="email">Work Email</Label>
            <Input id="email" type="email" autoComplete="email" placeholder="partner@firm.example" {...register('email')} />
            {errors.email && <p className="mt-1 text-xs text-rose-600">{errors.email.message}</p>}
          </div>

          <div>
            <Label htmlFor="password">Password</Label>
            <Input id="password" type="password" autoComplete="current-password" {...register('password')} />
            {errors.password && <p className="mt-1 text-xs text-rose-600">{errors.password.message}</p>}
          </div>

          <Button type="submit" className="w-full" disabled={isSubmitting}>
            {isSubmitting ? 'Signing in...' : 'Sign In'}
          </Button>
        </form>

        <div className="mt-6 border-t border-[#e7e5e4] pt-4">
          <div className="mb-2 flex items-center justify-between">
            <span className="flex items-center gap-1.5 text-xs font-semibold text-[#1c1917]">
              <Users className="h-3.5 w-3.5 text-[#065f46]" /> 1-Click Team Profiles (7 Users)
            </span>
            <span className="font-mono text-[10px] text-[#78716c]">Pass: &lt;Name&gt;@123</span>
          </div>
          <div className="grid grid-cols-2 gap-1.5 sm:grid-cols-3">
            {DEMO_PROFILES.map((p) => (
              <button
                key={p.email}
                type="button"
                onClick={() => selectDemoProfile(p.email, p.pass)}
                className="flex flex-col items-start rounded border border-[#e7e5e4] bg-[#faf8f5] p-2 text-left text-xs transition-colors hover:border-[#065f46] hover:bg-emerald-50/50"
              >
                <span className="font-medium text-[#1c1917]">{p.name}</span>
                <span className="text-[10px] text-[#78716c]">{p.role}</span>
              </button>
            ))}
          </div>
        </div>

        <p className="mt-4 text-center text-[11px] text-slate-400">
          Protected by HttpOnly session cookies, 30-min sliding timeout &amp; 5-attempt lockout policy.
        </p>
      </Card>
    </div>
  );
};
