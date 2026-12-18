import { forwardRef, useId, type TextareaHTMLAttributes } from 'react';
import { cn } from '../../lib/cn';

/** Labelled multi-line input with a character counter and an error linked by aria-describedby. */
export const TextArea = forwardRef<
  HTMLTextAreaElement,
  TextareaHTMLAttributes<HTMLTextAreaElement> & { label: string; error?: string; length?: number }
>(function TextArea({ label, error, length, maxLength, className, id, ...rest }, ref) {
  const autoId = useId();
  const inputId = id ?? autoId;
  const describedBy = [error ? `${inputId}-error` : null, maxLength ? `${inputId}-count` : null]
    .filter(Boolean)
    .join(' ');
  return (
    <div className={cn('flex flex-col gap-1.5', className)}>
      <label htmlFor={inputId} className="label-caps text-xs text-muted">
        {label}
      </label>
      <textarea
        ref={ref}
        id={inputId}
        rows={4}
        maxLength={maxLength}
        aria-invalid={error ? true : undefined}
        aria-describedby={describedBy || undefined}
        className={cn(
          'w-full rounded-control border bg-black/30 px-3.5 py-2.5 text-base text-text placeholder:text-muted/70',
          'focus:border-accent focus:outline-none',
          error ? 'border-critical' : 'border-glass-border',
        )}
        {...rest}
      />
      <div className="flex justify-between gap-2 text-sm">
        {error ? (
          <p id={`${inputId}-error`} className="text-critical">
            {error}
          </p>
        ) : (
          <span />
        )}
        {maxLength !== undefined && (
          <span id={`${inputId}-count`} className="num text-xs text-muted">
            {length ?? 0}/{maxLength}
          </span>
        )}
      </div>
    </div>
  );
});
