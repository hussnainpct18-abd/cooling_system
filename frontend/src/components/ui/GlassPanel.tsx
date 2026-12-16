import type { HTMLAttributes } from 'react';
import { cn } from '../../lib/cn';

/** Frosted-glass surface (24px radius). `strong` = more opaque, for text-heavy panels and sheets. */
export function GlassPanel({
  strong = false,
  className,
  ...rest
}: HTMLAttributes<HTMLDivElement> & { strong?: boolean }) {
  return <div className={cn(strong ? 'glass-strong' : 'glass', 'rounded-panel', className)} {...rest} />;
}
