import { Check } from 'lucide-react';
import { useEffect, useId, useRef, useState, type KeyboardEvent, type ReactNode } from 'react';
import { cn } from '../../lib/cn';

export interface MenuItem {
  key: string;
  label: ReactNode;
  icon?: ReactNode;
  onSelect: () => void;
  disabled?: boolean;
  hint?: string;
  /** Shows a check mark: for radio-style choices (Layers) and toggles (Reduce motion). */
  checked?: boolean;
}

/**
 * Button that opens a list of actions (WAI-ARIA menu button). Keyboard: Enter/Space/ArrowDown opens,
 * arrows move, Enter selects, Escape closes and returns focus to the button.
 */
export function Menu({
  trigger,
  items,
  label,
  align = 'end',
  placement = 'bottom',
  header,
}: {
  trigger: (props: {
    onClick: () => void;
    'aria-haspopup': 'menu';
    'aria-expanded': boolean;
    'aria-controls': string;
  }) => ReactNode;
  items: MenuItem[];
  label: string;
  align?: 'start' | 'end';
  placement?: 'bottom' | 'top';
  header?: ReactNode;
}) {
  const [open, setOpen] = useState(false);
  const [active, setActive] = useState(0);
  const menuId = useId();
  const rootRef = useRef<HTMLDivElement>(null);
  const itemRefs = useRef<Array<HTMLButtonElement | null>>([]);

  useEffect(() => {
    if (!open) return;
    itemRefs.current[active]?.focus();
  }, [open, active]);

  useEffect(() => {
    if (!open) return;
    function onPointerDown(event: PointerEvent) {
      if (!rootRef.current?.contains(event.target as Node)) setOpen(false);
    }
    document.addEventListener('pointerdown', onPointerDown);
    return () => document.removeEventListener('pointerdown', onPointerDown);
  }, [open]);

  function close() {
    setOpen(false);
    rootRef.current?.querySelector<HTMLElement>('[aria-haspopup="menu"]')?.focus();
  }

  function onKeyDown(event: KeyboardEvent) {
    if (!open) return;
    const enabled = items.map((it, i) => (it.disabled ? -1 : i)).filter((i) => i >= 0);
    const pos = enabled.indexOf(active);
    if (event.key === 'Escape') {
      event.preventDefault();
      event.stopPropagation();
      close();
    } else if (event.key === 'ArrowDown') {
      event.preventDefault();
      setActive(enabled[(pos + 1) % enabled.length] ?? 0);
    } else if (event.key === 'ArrowUp') {
      event.preventDefault();
      setActive(enabled[(pos - 1 + enabled.length) % enabled.length] ?? 0);
    } else if (event.key === 'Tab') {
      setOpen(false);
    }
  }

  return (
    <div ref={rootRef} className="relative" onKeyDown={onKeyDown}>
      {trigger({
        onClick: () => {
          setActive(
            Math.max(
              0,
              items.findIndex((i) => !i.disabled),
            ),
          );
          setOpen((o) => !o);
        },
        'aria-haspopup': 'menu',
        'aria-expanded': open,
        'aria-controls': menuId,
      })}
      {open && (
        <div
          id={menuId}
          role="menu"
          aria-label={label}
          className={cn(
            'glass-strong fade-in absolute z-30 min-w-60 rounded-control p-1.5',
            align === 'end' ? 'right-0' : 'left-0',
            placement === 'bottom' ? 'top-full mt-2' : 'bottom-full mb-2',
          )}
        >
          {header && <div className="px-3 py-2">{header}</div>}
          {items.map((item, i) => (
            <button
              key={item.key}
              ref={(el) => {
                itemRefs.current[i] = el;
              }}
              type="button"
              role={item.checked === undefined ? 'menuitem' : 'menuitemcheckbox'}
              aria-checked={item.checked}
              disabled={item.disabled}
              tabIndex={i === active ? 0 : -1}
              title={item.hint}
              onClick={() => {
                item.onSelect();
                close();
              }}
              className="flex min-h-11 w-full items-center gap-2.5 rounded-[10px] px-3 text-left text-sm hover:bg-white/10 focus:bg-white/10 focus:outline-none disabled:cursor-not-allowed disabled:opacity-45 disabled:hover:bg-transparent"
            >
              <span className="w-4 shrink-0 text-accent" aria-hidden="true">
                {item.checked ? <Check size={16} /> : item.icon}
              </span>
              <span className="flex-1">{item.label}</span>
              {item.hint && item.disabled && <span className="text-xs text-muted">{item.hint}</span>}
            </button>
          ))}
        </div>
      )}
    </div>
  );
}
