import { forwardRef, type ButtonHTMLAttributes, type ReactNode } from 'react';
import { cn } from '../../lib/cn';
import { Spinner } from './Spinner';

export interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  icon?: ReactNode;
  loading?: boolean;
  /** Icon-only button: `aria-label` is then required for screen readers. */
  iconOnly?: boolean;
}

const base =
  'inline-flex min-h-11 items-center justify-center gap-2 rounded-full px-4 text-sm font-semibold ' +
  'transition-colors duration-150 disabled:cursor-not-allowed disabled:opacity-50';

/** Secondary action on glass. 44px tall (touch target). */
export const GlassButton = forwardRef<HTMLButtonElement, ButtonProps>(function GlassButton(
  { icon, loading, iconOnly, className, children, disabled, type = 'button', ...rest },
  ref,
) {
  return (
    <button
      ref={ref}
      type={type}
      disabled={disabled || loading}
      aria-busy={loading || undefined}
      className={cn(base, 'glass text-text hover:bg-white/10', iconOnly && 'w-11 px-0', className)}
      {...rest}
    >
      {loading ? <Spinner label="Working" /> : icon}
      {!iconOnly && children}
    </button>
  );
});

/** Primary action: yellow with near-black text (contrast 12:1). */
export const AccentButton = forwardRef<HTMLButtonElement, ButtonProps>(function AccentButton(
  { icon, loading, iconOnly, className, children, disabled, type = 'button', ...rest },
  ref,
) {
  return (
    <button
      ref={ref}
      type={type}
      disabled={disabled || loading}
      aria-busy={loading || undefined}
      className={cn(
        base,
        'bg-accent text-on-accent hover:brightness-105',
        iconOnly && 'w-11 px-0',
        className,
      )}
      {...rest}
    >
      {loading ? <Spinner label="Working" /> : icon}
      {!iconOnly && children}
    </button>
  );
});
