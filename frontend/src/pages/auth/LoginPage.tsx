import React, { useState } from 'react';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { z } from 'zod';
import { useNavigate } from 'react-router-dom';
import { useQueryClient } from '@tanstack/react-query';
import { Lock, ShieldCheck } from 'lucide-react';
import { apiClient, extractProblemMessage } from '@/api/client';
import { useAuth } from '@/contexts/AuthContext';
import { Button, Card, Input, Label } from '@/components/ui/primitives';

export const loginSchema = z.object({
  email: z.string().trim().email('Enter a valid email address'),
  password: z.string().min(1, 'Password is required'),
});

type LoginFormValues = z.infer<typeof loginSchema>;

export const LoginPage: React.FC = () => {
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const { refreshAuth } = useAuth();
  const [errorMsg, setErrorMsg] = useState<string | null>(null);
  const [isLockedOut, setIsLockedOut] = useState(false);

  const {
    register,
    handleSubmit,
    formState: { errors, isSubmitting },
  } = useForm<LoginFormValues>({
    resolver: zodResolver(loginSchema),
  });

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
      <Card className="w-full max-w-md border-[#e7e5e4] bg-white p-8 shadow-sm">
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
            <Input id="email" type="email" autoComplete="email" placeholder="name@yourfirm.com" {...register('email')} />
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

        <p className="mt-6 text-center text-[11px] text-slate-400">
          Protected by HttpOnly session cookies, 30-min sliding timeout &amp; 5-attempt lockout policy.
        </p>
      </Card>
    </div>
  );
};
