import React from 'react';

interface PageHeaderProps {
  title: string;
  subtitle?: string;
  actions?: React.ReactNode;
}

export const PageHeader: React.FC<PageHeaderProps> = ({ title, subtitle, actions }) => (
  <div className="mb-6 flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between border-b border-[#e7e5e4] pb-4">
    <div>
      <h1 className="font-serif text-2xl sm:text-3xl font-semibold tracking-tight text-[#1c1917]">{title}</h1>
      {subtitle && <p className="mt-1 text-sm text-[#57534e]">{subtitle}</p>}
    </div>
    {actions && <div className="flex flex-wrap items-center gap-2">{actions}</div>}
  </div>
);
