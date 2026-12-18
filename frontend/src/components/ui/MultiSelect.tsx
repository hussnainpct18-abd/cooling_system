import type { ReactNode } from 'react';
import { cn } from '../../lib/cn';

export interface MultiOption<T extends string> {
  value: T;
  label: string;
  icon?: ReactNode;
}

/**
 * A group of pill checkboxes (real <input type="checkbox">, so Space toggles and screen readers say
 * "checked"). Checked pills are white with dark text, like the selected tab.
 */
export function MultiSelect<T extends string>({
  legend,
  options,
  value,
  onChange,
  className,
}: {
  legend: string;
  options: MultiOption<T>[];
  value: T[];
  onChange: (value: T[]) => void;
  className?: string;
}) {
  function toggle(option: T) {
    onChange(value.includes(option) ? value.filter((v) => v !== option) : [...value, option]);
  }

  return (
    <fieldset className={cn('flex flex-col gap-1.5', className)}>
      <legend className="label-caps mb-1.5 text-xs text-muted">{legend}</legend>
      <div className="flex flex-wrap gap-1.5">
        {options.map((o) => {
          const checked = value.includes(o.value);
          return (
            <label
              key={o.value}
              className={cn(
                'inline-flex min-h-9 cursor-pointer items-center gap-1.5 rounded-full border px-3 text-xs font-semibold uppercase tracking-wide transition-colors duration-150',
                'focus-within:ring-2 focus-within:ring-accent',
                checked
                  ? 'border-transparent bg-selected text-on-selected'
                  : 'border-glass-border text-muted hover:text-text',
              )}
            >
              <input type="checkbox" className="sr-only" checked={checked} onChange={() => toggle(o.value)} />
              {o.icon && <span aria-hidden="true">{o.icon}</span>}
              {o.label}
            </label>
          );
        })}
      </div>
    </fieldset>
  );
}
