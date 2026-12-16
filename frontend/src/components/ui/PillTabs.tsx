import { useRef, type KeyboardEvent } from 'react';
import { cn } from '../../lib/cn';

export interface PillTab<T extends string> {
  value: T;
  label: string;
  disabled?: boolean;
  hint?: string; // shown as a tooltip, e.g. why it is disabled
}

/**
 * A row of pill-shaped tabs; the selected one is a white pill with dark text.
 * Keyboard: Left/Right move between tabs (WAI-ARIA tabs pattern, roving tabindex).
 */
export function PillTabs<T extends string>({
  tabs,
  value,
  onChange,
  label,
  className,
}: {
  tabs: PillTab<T>[];
  value: T;
  onChange: (value: T) => void;
  label: string;
  className?: string;
}) {
  const refs = useRef<Array<HTMLButtonElement | null>>([]);
  const enabled = tabs.filter((t) => !t.disabled);

  function onKeyDown(event: KeyboardEvent) {
    if (event.key !== 'ArrowRight' && event.key !== 'ArrowLeft') return;
    event.preventDefault();
    const index = enabled.findIndex((t) => t.value === value);
    const step = event.key === 'ArrowRight' ? 1 : -1;
    const next = enabled[(index + step + enabled.length) % enabled.length];
    if (!next) return;
    onChange(next.value);
    refs.current[tabs.indexOf(next)]?.focus();
  }

  return (
    <div
      role="tablist"
      aria-label={label}
      onKeyDown={onKeyDown}
      className={cn('glass inline-flex gap-1 rounded-full p-1', className)}
    >
      {tabs.map((tab, i) => {
        const selected = tab.value === value;
        return (
          <button
            key={tab.value}
            ref={(el) => {
              refs.current[i] = el;
            }}
            type="button"
            role="tab"
            aria-selected={selected}
            tabIndex={selected ? 0 : -1}
            disabled={tab.disabled}
            title={tab.hint}
            onClick={() => onChange(tab.value)}
            className={cn(
              'num min-h-9 whitespace-nowrap rounded-full px-3 text-xs font-semibold uppercase tracking-wide transition-colors duration-150',
              selected ? 'bg-selected text-on-selected' : 'text-muted hover:text-text',
              tab.disabled && 'cursor-not-allowed opacity-40 hover:text-muted',
            )}
          >
            {tab.label}
          </button>
        );
      })}
    </div>
  );
}
