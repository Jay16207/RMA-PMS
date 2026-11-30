import * as React from 'react';
import { cn } from '@/lib/utils';

export const Button = React.forwardRef<
  HTMLButtonElement,
  React.ButtonHTMLAttributes<HTMLButtonElement> & {
    variant?: 'primary' | 'secondary' | 'outline' | 'ghost' | 'danger';
    size?: 'sm' | 'md' | 'lg';
  }
>(({ className, variant = 'primary', size = 'md', ...props }, ref) => {
  const variants = {
    primary: 'bg-[#065f46] text-white hover:bg-[#064e3b] shadow-2xs disabled:opacity-50',
    secondary: 'bg-[#f5f3ef] text-[#1c1917] hover:bg-[#e7e5e4] disabled:opacity-50',
    outline: 'border border-[#e7e5e4] bg-white text-[#1c1917] hover:bg-[#faf8f5] disabled:opacity-50',
    ghost: 'text-[#57534e] hover:bg-[#f5f3ef] hover:text-[#1c1917] disabled:opacity-50',
    danger: 'bg-rose-700 text-white hover:bg-rose-800 shadow-2xs disabled:opacity-50',
  };
  const sizes = {
    sm: 'h-8 px-3 text-xs',
    md: 'h-9 px-4 text-sm',
    lg: 'h-10 px-5 text-sm',
  };
  return (
    <button
      ref={ref}
      className={cn(
        'inline-flex items-center justify-center gap-2 rounded-md font-medium transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#065f46]/40 disabled:pointer-events-none cursor-pointer',
        variants[variant],
        sizes[size],
        className,
      )}
      {...props}
    />
  );
});
Button.displayName = 'Button';

export const Input = React.forwardRef<HTMLInputElement, React.InputHTMLAttributes<HTMLInputElement>>(
  ({ className, ...props }, ref) => (
    <input
      ref={ref}
      className={cn(
        'flex h-9 w-full rounded-md border border-[#e7e5e4] bg-white px-3 py-1 text-sm text-[#1c1917] shadow-2xs transition-colors placeholder:text-[#a8a29e] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#065f46]/30 focus-visible:border-[#065f46] disabled:cursor-not-allowed disabled:bg-[#faf8f5]',
        className,
      )}
      {...props}
    />
  ),
);
Input.displayName = 'Input';

export const Select = React.forwardRef<HTMLSelectElement, React.SelectHTMLAttributes<HTMLSelectElement>>(
  ({ className, children, ...props }, ref) => (
    <select
      ref={ref}
      className={cn(
        'flex h-9 w-full rounded-md border border-[#e7e5e4] bg-white px-3 py-1 text-sm text-[#1c1917] shadow-2xs focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#065f46]/30 focus-visible:border-[#065f46] disabled:bg-[#faf8f5]',
        className,
      )}
      {...props}
    >
      {children}
    </select>
  ),
);
Select.displayName = 'Select';

export const Label: React.FC<React.LabelHTMLAttributes<HTMLLabelElement>> = ({ className, ...props }) => (
  <label className={cn('block text-[11px] font-semibold uppercase tracking-wider text-[#57534e] mb-1', className)} {...props} />
);

export const Card: React.FC<React.HTMLAttributes<HTMLDivElement>> = ({ className, ...props }) => (
  <div className={cn('rounded-xl border border-[#e7e5e4] bg-white shadow-2xs', className)} {...props} />
);

export const Skeleton: React.FC<{ className?: string }> = ({ className }) => (
  <div className={cn('animate-pulse rounded bg-[#e7e5e4]', className)} />
);

export const AlertBanner: React.FC<{
  variant: 'success' | 'error' | 'info';
  message: string | null;
  onDismiss?: () => void;
}> = ({ variant, message, onDismiss }) => {
  if (!message) return null;
  const styles = {
    success: 'border-emerald-200 bg-[#ecfdf5] text-[#065f46]',
    error: 'border-rose-200 bg-rose-50 text-rose-700',
    info: 'border-amber-200 bg-amber-50 text-amber-800',
  }[variant];
  return (
    <div role={variant === 'error' ? 'alert' : 'status'} className={cn('flex items-center justify-between rounded-lg border px-4 py-2.5 text-xs font-medium', styles)}>
      <span>{message}</span>
      {onDismiss && (
        <button type="button" onClick={onDismiss} className="ml-3 underline hover:no-underline cursor-pointer">
          Dismiss
        </button>
      )}
    </div>
  );
};

export const Modal: React.FC<{
  open: boolean;
  onClose: () => void;
  title: string;
  subtitle?: string;
  maxWidthClass?: string;
  children: React.ReactNode;
}> = ({ open, onClose, title, subtitle, maxWidthClass = 'max-w-md', children }) => {
  React.useEffect(() => {
    if (!open) return;
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') onClose();
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [open, onClose]);

  if (!open) return null;
  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4 overflow-y-auto" onClick={onClose}>
      <div
        className={cn('w-full rounded-xl border border-[#e7e5e4] bg-white p-5 shadow-xl space-y-3 text-xs', maxWidthClass)}
        onClick={(e) => e.stopPropagation()}
      >
        <div className="flex items-start justify-between gap-2">
          <div>
            <h2 className="font-serif text-lg font-semibold text-[#1c1917]">{title}</h2>
            {subtitle && <p className="mt-0.5 text-xs text-[#57534e]">{subtitle}</p>}
          </div>
          <button type="button" onClick={onClose} className="text-xs text-[#78716c] hover:text-[#1c1917] cursor-pointer">
            Close
          </button>
        </div>
        {children}
      </div>
    </div>
  );
};
