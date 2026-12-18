import type { ReactNode } from 'react';
import { cn } from '../../lib/cn';

export interface TimelineItem {
  id: string | number;
  icon: ReactNode;
  title: string;
  time: ReactNode;
  actor?: string;
  note?: string | null;
  tone?: 'neutral' | 'warning' | 'critical' | 'ok';
  /** e.g. "Saving…" for an optimistic entry. */
  pending?: boolean;
}

const toneClass = {
  neutral: 'text-text bg-white/10',
  warning: 'text-warning bg-warning/15',
  critical: 'text-critical bg-critical/15',
  ok: 'text-ok bg-ok/15',
};

/** Vertical list of events (oldest first), each with icon, title, time, who did it and an optional note. */
export function Timeline({ items, label }: { items: TimelineItem[]; label: string }) {
  return (
    <ol aria-label={label} className="relative flex flex-col gap-4">
      {items.map((item, i) => (
        <li key={item.id} className={cn('relative flex gap-3', item.pending && 'opacity-70')}>
          {i < items.length - 1 && (
            <span
              aria-hidden="true"
              className="absolute left-4 top-9 h-[calc(100%-1.25rem)] w-px bg-glass-border"
            />
          )}
          <span
            aria-hidden="true"
            className={cn(
              'flex h-8 w-8 shrink-0 items-center justify-center rounded-full',
              toneClass[item.tone ?? 'neutral'],
            )}
          >
            {item.icon}
          </span>
          <div className="min-w-0 flex-1">
            <p className="text-sm font-semibold">
              {item.title}
              {item.pending && <span className="ml-2 text-xs font-normal text-muted">Saving…</span>}
            </p>
            <p className="num text-xs text-muted">
              {item.time}
              {item.actor && <> · {item.actor}</>}
            </p>
            {item.note && <p className="mt-1 whitespace-pre-wrap break-words text-sm">{item.note}</p>}
          </div>
        </li>
      ))}
    </ol>
  );
}
