import { useId, useRef, type ReactNode } from 'react';
import { createPortal } from 'react-dom';
import { AccentButton, GlassButton } from './GlassButton';
import { useDismiss } from './useDismiss';

/** Confirmation dialog for actions with side effects (e.g. calling the weather provider now). */
export function ConfirmDialog({
  open,
  title,
  children,
  confirmLabel,
  onConfirm,
  onCancel,
  busy = false,
}: {
  open: boolean;
  title: string;
  children: ReactNode;
  confirmLabel: string;
  onConfirm: () => void;
  onCancel: () => void;
  busy?: boolean;
}) {
  const ref = useRef<HTMLDivElement>(null);
  const titleId = useId();
  const bodyId = useId();
  useDismiss(open, ref, () => !busy && onCancel());
  if (!open) return null;

  return createPortal(
    <div className="fixed inset-0 z-50 flex items-center justify-center p-4">
      <div
        className="fade-in absolute inset-0 bg-black/55"
        aria-hidden="true"
        onClick={() => !busy && onCancel()}
      />
      <div
        ref={ref}
        role="alertdialog"
        aria-modal="true"
        aria-labelledby={titleId}
        aria-describedby={bodyId}
        className="glass-strong fade-in relative w-full max-w-md rounded-panel p-6"
      >
        <h2 id={titleId} className="label-caps text-lg">
          {title}
        </h2>
        <div id={bodyId} className="mt-2 text-sm text-muted">
          {children}
        </div>
        <div className="mt-6 flex justify-end gap-2">
          <GlassButton onClick={onCancel} disabled={busy} data-autofocus>
            Cancel
          </GlassButton>
          <AccentButton onClick={onConfirm} loading={busy}>
            {confirmLabel}
          </AccentButton>
        </div>
      </div>
    </div>,
    document.body,
  );
}
