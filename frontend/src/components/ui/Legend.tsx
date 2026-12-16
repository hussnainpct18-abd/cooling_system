import type { ReactNode } from 'react';
import { legendGradient, type ColorStop } from '../../lib/colorScale';
import { cn } from '../../lib/cn';

/** Gradient bar with labelled ends and middle stops, for a continuous colour scale. */
export function GradientLegend({
  title,
  stops,
  unit,
  className,
}: {
  title: string;
  stops: readonly ColorStop[];
  unit: string;
  className?: string;
}) {
  return (
    <figure className={cn('min-w-56', className)} aria-label={`${title} colour scale`}>
      <figcaption className="label-caps mb-2 text-xs text-muted">{title}</figcaption>
      <div className="h-2.5 rounded-full" style={{ background: legendGradient(stops) }} aria-hidden="true" />
      <div className="num mt-1.5 flex justify-between text-xs text-muted">
        {stops.map((s) => (
          <span key={s.value}>
            {s.value}
            {unit}
          </span>
        ))}
      </div>
    </figure>
  );
}

/** List legend: a swatch + label per item (for categories such as Fresh / Stale). */
export function KeyLegend({
  title,
  items,
  className,
}: {
  title: string;
  items: Array<{ swatch: ReactNode; label: string }>;
  className?: string;
}) {
  return (
    <div className={cn('min-w-56', className)}>
      <p className="label-caps mb-2 text-xs text-muted">{title}</p>
      <ul className="flex flex-col gap-1.5 text-sm">
        {items.map((item) => (
          <li key={item.label} className="flex items-center gap-2">
            {item.swatch}
            {item.label}
          </li>
        ))}
      </ul>
    </div>
  );
}
