import type { ReactNode } from 'react';
import { cn } from '../../lib/cn';

export interface KeyValue {
  label: string;
  value: ReactNode;
}

/** Label/value pairs as a <dl> (read by screen readers as "term, definition"). */
export function KeyValueGrid({ items, className }: { items: KeyValue[]; className?: string }) {
  return (
    <dl className={cn('num grid grid-cols-[auto_1fr] gap-x-4 gap-y-1.5 text-sm', className)}>
      {items.map((item) => (
        <div key={item.label} className="contents">
          <dt className="text-muted">{item.label}</dt>
          <dd className="min-w-0 break-words">{item.value}</dd>
        </div>
      ))}
    </dl>
  );
}
