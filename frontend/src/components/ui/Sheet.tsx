import { X } from 'lucide-react';
import { useId, useRef, type ReactNode } from 'react';
import { createPortal } from 'react-dom';
import { cn } from '../../lib/cn';
import { GlassButton } from './GlassButton';
import { useDismiss } from './useDismiss';

/**
 * Side drawer (right on desktop, bottom on phones). Modal: Escape or the X closes it, focus is trapped
 * inside and returns to the opener afterwards.
 */
export function Sheet({
  open,
  onClose,
  title,
  subtitle,
  children,
  className,
}: {
  open: boolean;
  onClose: () => void;
  title: string;
  subtitle?: ReactNode;
  children: ReactNode;
  className?: string;
}) {
  const ref = useRef<HTMLDivElement>(null);
  const titleId = useId();
  useDismiss(open, ref, onClose);
  if (!open) return null;

  return createPortal(
    <div className="fixed inset-0 z-40">
      <div className="fade-in absolute inset-0 bg-black/40" onClick={onClose} aria-hidden="true" />
      <div
        ref={ref}
        role="dialog"
        aria-modal="true"
        aria-labelledby={titleId}
        tabIndex={-1}
        className={cn(
          'glass-strong fade-in absolute flex flex-col overflow-hidden',
          'inset-x-2 bottom-2 max-h-[85vh] rounded-panel',
          'md:inset-x-auto md:bottom-4 md:right-4 md:top-4 md:max-h-none md:w-[440px]',
          className,
        )}
      >
        <header className="flex items-start justify-between gap-3 p-5 pb-3">
          <div>
            <h2 id={titleId} className="label-caps text-lg">
              {title}
            </h2>
            {subtitle && <div className="mt-0.5 text-sm text-muted">{subtitle}</div>}
          </div>
          <GlassButton
            iconOnly
            aria-label="Close"
            icon={<X size={18} aria-hidden="true" />}
            onClick={onClose}
          />
        </header>
        <div className="flex-1 overflow-y-auto px-5 pb-5">{children}</div>
      </div>
    </div>,
    document.body,
  );
}
