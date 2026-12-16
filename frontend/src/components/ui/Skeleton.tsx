import { cn } from '../../lib/cn';

/** Placeholder block while data loads (shimmer stops under reduced motion). */
export function Skeleton({ className }: { className?: string }) {
  return <div aria-hidden="true" className={cn('shimmer rounded-control', className)} />;
}
