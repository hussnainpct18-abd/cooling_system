import type { ReactNode } from 'react';
import { cn } from '../../lib/cn';

export type BadgeTone = 'neutral' | 'ok' | 'warning' | 'critical' | 'stale' | 'accent';

const tones: Record<BadgeTone, string> = {
  neutral: 'bg-white/10 text-text',
  ok: 'bg-ok/15 text-ok',
  warning: 'bg-warning/15 text-warning',
  critical: 'bg-critical/15 text-critical',
  stale: 'bg-stale/15 text-stale border border-dashed border-stale/70',
  accent: 'bg-accent text-on-accent',
};

/** Small uppercase pill. Always carries a TEXT label so colour is never the only signal. */
export function Badge({
  tone = 'neutral',
  icon,
  children,
  className,
}: {
  tone?: BadgeTone;
  icon?: ReactNode;
  children: ReactNode;
  className?: string;
}) {
  return (
    <span
      className={cn(
        'inline-flex items-center gap-1 rounded-full px-2 py-0.5 text-xs font-semibold uppercase tracking-wide',
        tones[tone],
        className,
      )}
    >
      {icon}
      {children}
    </span>
  );
}
