import React from 'react';
import { cn } from '@/lib/utils';

const STATUS_STYLES: Record<string, string> = {
  Active: 'bg-emerald-50 text-emerald-700 border-emerald-200',
  Approved: 'bg-emerald-50 text-emerald-700 border-emerald-200',
  Completed: 'bg-emerald-50 text-emerald-700 border-emerald-200',
  Paid: 'bg-emerald-50 text-emerald-700 border-emerald-200',
  Inactive: 'bg-slate-100 text-slate-600 border-slate-200',
  Draft: 'bg-slate-100 text-slate-700 border-slate-200',
  OnHold: 'bg-amber-50 text-amber-700 border-amber-200',
  Pending: 'bg-amber-50 text-amber-700 border-amber-200',
  PendingApproval: 'bg-amber-50 text-amber-700 border-amber-200',
  Prospective: 'bg-sky-50 text-sky-700 border-sky-200',
  ReworkRequired: 'bg-orange-50 text-orange-700 border-orange-200',
  Overdue: 'bg-rose-50 text-rose-700 border-rose-200',
  Closed: 'bg-rose-50 text-rose-700 border-rose-200',
  Cancelled: 'bg-rose-50 text-rose-700 border-rose-200',
  Resigned: 'bg-slate-100 text-slate-600 border-slate-200',
  OnLeave: 'bg-amber-50 text-amber-700 border-amber-200',
  Terminated: 'bg-rose-50 text-rose-700 border-rose-200',
  ManagementEstimate: 'bg-indigo-50 text-indigo-700 border-indigo-200',
};

export const StatusBadge: React.FC<{ status: string; label?: string; className?: string }> = ({
  status,
  label,
  className,
}) => {
  const style = STATUS_STYLES[status] ?? 'bg-slate-100 text-slate-700 border-slate-200';
  return (
    <span
      className={cn(
        'inline-flex items-center rounded-full border px-2.5 py-0.5 text-xs font-medium whitespace-nowrap',
        style,
        className,
      )}
    >
      {label ?? status.replace(/([a-z])([A-Z])/g, '$1 $2')}
    </span>
  );
};
