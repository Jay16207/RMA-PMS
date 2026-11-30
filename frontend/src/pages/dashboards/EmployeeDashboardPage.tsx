import React from 'react';
import { useNavigate } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { AlertTriangle, CheckSquare, Clock, RefreshCcw } from 'lucide-react';
import { apiClient } from '@/api/client';
import { formatDateIN } from '@/lib/format';
import { PageHeader } from '@/components/common/PageHeader';
import { PermissionGate } from '@/components/common/PermissionGate';
import { StatusBadge } from '@/components/common/StatusBadge';
import { Card, Skeleton } from '@/components/ui/primitives';

export const EmployeeDashboardPage: React.FC = () => {
  const navigate = useNavigate();

  const { data, isLoading } = useQuery({
    queryKey: ['tasks', 'employee-dashboard'],
    queryFn: async () => (await apiClient.GET('/api/v1/tasks/dashboard/employee')).data,
  });

  if (isLoading) return <Skeleton className="h-64 w-full" />;

  return (
    <PermissionGate module="Tasks" action="View" showForbiddenScreen>
      <PageHeader title="My Work Dashboard" subtitle="Today's priorities, upcoming deadlines, rework queue, and pending items." />

      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-6 mb-6">
        <Card className="p-4"><div className="text-xs text-slate-500 uppercase font-semibold">Open Tasks</div><div className="mt-1 text-2xl font-bold">{data?.myOpenTasks ?? 0}</div></Card>
        <Card className="p-4"><div className="text-xs text-slate-500 uppercase font-semibold">Due Today</div><div className="mt-1 text-2xl font-bold text-amber-600">{data?.dueTodayCount ?? 0}</div></Card>
        <Card className="p-4"><div className="text-xs text-slate-500 uppercase font-semibold">Overdue</div><div className="mt-1 text-2xl font-bold text-rose-600">{data?.overdueCount ?? 0}</div></Card>
        <Card className="p-4"><div className="text-xs text-slate-500 uppercase font-semibold">Awaiting Client</div><div className="mt-1 text-2xl font-bold">{data?.awaitingClientInfoCount ?? 0}</div></Card>
        <Card className="p-4"><div className="text-xs text-slate-500 uppercase font-semibold">Awaiting Review</div><div className="mt-1 text-2xl font-bold text-sky-600">{data?.awaitingReviewCount ?? 0}</div></Card>
        <Card className="p-4"><div className="text-xs text-slate-500 uppercase font-semibold">Rework Queue</div><div className="mt-1 text-2xl font-bold text-orange-600">{data?.reworkRequiredCount ?? 0}</div></Card>
      </div>

      <div className="grid gap-6 lg:grid-cols-3">
        <Card className="p-5">
          <h3 className="flex items-center gap-2 text-sm font-bold text-slate-900 mb-3">
            <AlertTriangle className="h-4 w-4 text-rose-600" /> Today &amp; Overdue Priorities
          </h3>
          <div className="space-y-2">
            {(data?.todayPriorities ?? []).length === 0 ? (
              <p className="text-xs text-slate-400">No urgent items due today.</p>
            ) : (
              data?.todayPriorities.map((t) => (
                <button
                  key={t.id}
                  onClick={() => navigate(`/tasks/${t.id}`)}
                  className="block w-full rounded border border-slate-200 p-2.5 text-left hover:bg-slate-50 cursor-pointer"
                >
                  <div className="text-xs font-semibold text-slate-900">{t.title}</div>
                  <div className="mt-1 flex justify-between text-[11px] text-slate-500">
                    <span>{t.clientName}</span>
                    <span>{formatDateIN(t.dueDate)}</span>
                  </div>
                </button>
              ))
            )}
          </div>
        </Card>

        <Card className="p-5">
          <h3 className="flex items-center gap-2 text-sm font-bold text-slate-900 mb-3">
            <Clock className="h-4 w-4 text-sky-600" /> Upcoming Deadlines (7 Days)
          </h3>
          <div className="space-y-2">
            {(data?.upcomingDeadlines ?? []).length === 0 ? (
              <p className="text-xs text-slate-400">No deadlines in the next 7 days.</p>
            ) : (
              data?.upcomingDeadlines.map((t) => (
                <button
                  key={t.id}
                  onClick={() => navigate(`/tasks/${t.id}`)}
                  className="block w-full rounded border border-slate-200 p-2.5 text-left hover:bg-slate-50 cursor-pointer"
                >
                  <div className="text-xs font-semibold text-slate-900">{t.title}</div>
                  <div className="mt-1 flex justify-between text-[11px] text-slate-500">
                    <span>{t.clientName}</span>
                    <span>{formatDateIN(t.dueDate)}</span>
                  </div>
                </button>
              ))
            )}
          </div>
        </Card>

        <Card className="p-5">
          <h3 className="flex items-center gap-2 text-sm font-bold text-slate-900 mb-3">
            <RefreshCcw className="h-4 w-4 text-orange-600" /> Rework Queue
          </h3>
          <div className="space-y-2">
            {(data?.reworkQueue ?? []).length === 0 ? (
              <p className="flex items-center gap-1.5 text-xs text-slate-400">
                <CheckSquare className="h-3.5 w-3.5" /> Clean — no tasks pending rework.
              </p>
            ) : (
              data?.reworkQueue.map((t) => (
                <button
                  key={t.id}
                  onClick={() => navigate(`/tasks/${t.id}`)}
                  className="block w-full rounded border border-orange-200 bg-orange-50/40 p-2.5 text-left hover:bg-orange-50 cursor-pointer"
                >
                  <div className="text-xs font-semibold text-slate-900">{t.title}</div>
                  <div className="mt-1 flex items-center justify-between text-[11px] text-slate-500">
                    <span>{t.clientName}</span>
                    <StatusBadge status={t.status} />
                  </div>
                </button>
              ))
            )}
          </div>
        </Card>
      </div>
    </PermissionGate>
  );
};
