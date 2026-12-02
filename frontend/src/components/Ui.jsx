export function PageHeading({ title, description, actions }) {
  return (
    <div className="mb-6 flex flex-wrap items-end justify-between gap-4">
      <div>
        <h1 className="text-2xl font-bold tracking-tight text-slate-900">{title}</h1>
        {description && <p className="mt-1 text-sm text-slate-600">{description}</p>}
      </div>
      {actions}
    </div>
  );
}

export function InlineError({ children }) {
  return children ? (
    <div role="alert" className="rounded-lg border border-rose-200 bg-rose-50 px-4 py-3 text-sm text-rose-800">
      {children}
    </div>
  ) : null;
}

export function LoadingState({ label = 'Loading…' }) {
  return <p className="py-8 text-center text-sm text-slate-500" role="status">{label}</p>;
}

export function EmptyState({ children }) {
  return <p className="rounded-xl border border-dashed border-slate-300 bg-white p-8 text-center text-sm text-slate-500">{children}</p>;
}

export function StatusBadge({ children }) {
  const styles = {
    Confirmed: 'bg-emerald-50 text-emerald-700',
    Published: 'bg-emerald-50 text-emerald-700',
    Present: 'bg-emerald-50 text-emerald-700',
    'Event Cancelled': 'bg-rose-50 text-rose-700',
    Waitlisted: 'bg-amber-50 text-amber-800',
    Draft: 'bg-slate-100 text-slate-700',
    Cancelled: 'bg-rose-50 text-rose-700',
    Absent: 'bg-rose-50 text-rose-700',
    Completed: 'bg-indigo-50 text-indigo-700',
  };
  return (
    <span className={`inline-flex rounded-full px-2.5 py-1 text-xs font-semibold ${styles[children] || 'bg-slate-100 text-slate-700'}`}>
      {children}
    </span>
  );
}

export const formatDateTime = (value) => new Date(value).toLocaleString(undefined, {
  dateStyle: 'medium',
  timeStyle: 'short',
});
