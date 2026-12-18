import { Search } from 'lucide-react';
import { useEffect, useId, useRef, useState } from 'react';
import { cn } from '../../lib/cn';

/** Search box that reports its text 300 ms after the user stops typing (one API call, not one per key). */
export function SearchInput({
  label,
  value,
  onChange,
  placeholder,
  delayMs = 300,
  className,
}: {
  label: string;
  value: string;
  onChange: (value: string) => void;
  placeholder?: string;
  delayMs?: number;
  className?: string;
}) {
  const id = useId();
  const [text, setText] = useState(value);
  const onChangeRef = useRef(onChange);
  onChangeRef.current = onChange;

  // Follow outside changes (e.g. "Clear filters" or Back in the browser).
  useEffect(() => setText(value), [value]);

  useEffect(() => {
    if (text === value) return;
    const timer = window.setTimeout(() => onChangeRef.current(text), delayMs);
    return () => window.clearTimeout(timer);
  }, [text, value, delayMs]);

  return (
    <div className={cn('flex flex-col gap-1.5', className)}>
      <label htmlFor={id} className="label-caps text-xs text-muted">
        {label}
      </label>
      <div className="relative">
        <Search
          size={16}
          aria-hidden="true"
          className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 text-muted"
        />
        <input
          id={id}
          type="search"
          value={text}
          placeholder={placeholder}
          maxLength={100}
          onChange={(e) => setText(e.target.value)}
          className="min-h-11 w-full rounded-control border border-glass-border bg-black/30 pl-9 pr-3 text-sm text-text placeholder:text-muted/70 focus:border-accent focus:outline-none"
        />
      </div>
    </div>
  );
}
