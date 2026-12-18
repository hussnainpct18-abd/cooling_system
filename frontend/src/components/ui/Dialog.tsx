import { useEffect, useId, useRef, useState, type FormEvent, type ReactNode } from 'react';
import { createPortal } from 'react-dom';
import { cn } from '../../lib/cn';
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

/**
 * Dialog around a small form (e.g. "Resolve with a note"). Same behaviour as ConfirmDialog: modal, focus
 * trapped inside, Escape closes, focus returns to the button that opened it. Submitting = Enter or the
 * primary button; `error` shows a message from the server above the buttons.
 *
 * Unsaved-changes guard: when `dirty` is true, Cancel / Escape / a click outside first asks
 * "Discard changes?" inside the dialog (Keep editing | Discard) instead of closing straight away.
 */
export function FormDialog({
  open,
  title,
  description,
  children,
  submitLabel,
  onSubmit,
  onCancel,
  busy = false,
  error,
  dirty = false,
  wide = false,
}: {
  open: boolean;
  title: string;
  description?: ReactNode;
  children: ReactNode;
  submitLabel: string;
  onSubmit: (event: FormEvent<HTMLFormElement>) => void;
  onCancel: () => void;
  busy?: boolean;
  error?: string;
  /** The form has changes that are not saved yet. */
  dirty?: boolean;
  /** Wider dialog for forms with two columns of fields. */
  wide?: boolean;
}) {
  const ref = useRef<HTMLDivElement>(null);
  const keepRef = useRef<HTMLButtonElement>(null);
  const titleId = useId();
  const bodyId = useId();
  const [askDiscard, setAskDiscard] = useState(false);

  useEffect(() => {
    if (!open) setAskDiscard(false);
  }, [open]);
  useEffect(() => {
    if (askDiscard) keepRef.current?.focus();
  }, [askDiscard]);

  function requestClose() {
    if (busy) return;
    if (dirty && !askDiscard) setAskDiscard(true);
    else onCancel();
  }

  useDismiss(open, ref, requestClose);
  if (!open) return null;

  return createPortal(
    <div className="fixed inset-0 z-50 flex items-center justify-center p-4">
      <div className="fade-in absolute inset-0 bg-black/55" aria-hidden="true" onClick={requestClose} />
      <div
        ref={ref}
        role="dialog"
        aria-modal="true"
        aria-labelledby={titleId}
        aria-describedby={description ? bodyId : undefined}
        className={cn(
          'glass-strong fade-in relative max-h-[calc(100vh-2rem)] w-full overflow-y-auto rounded-panel p-6',
          wide ? 'max-w-2xl' : 'max-w-md',
        )}
      >
        <h2 id={titleId} className="label-caps text-lg">
          {title}
        </h2>
        {description && (
          <div id={bodyId} className="mt-2 text-sm text-muted">
            {description}
          </div>
        )}
        <form onSubmit={onSubmit} noValidate className="mt-4 flex flex-col gap-4">
          {children}
          {error && (
            <p role="alert" className="text-sm text-critical">
              {error}
            </p>
          )}
          {askDiscard ? (
            <div role="alert" className="flex flex-wrap items-center justify-end gap-2">
              <p className="mr-auto text-sm font-semibold">Discard changes?</p>
              <GlassButton ref={keepRef} onClick={() => setAskDiscard(false)}>
                Keep editing
              </GlassButton>
              <AccentButton onClick={onCancel}>Discard</AccentButton>
            </div>
          ) : (
            <div className="flex justify-end gap-2">
              <GlassButton onClick={requestClose} disabled={busy}>
                Cancel
              </GlassButton>
              <AccentButton type="submit" loading={busy}>
                {submitLabel}
              </AccentButton>
            </div>
          )}
        </form>
      </div>
    </div>,
    document.body,
  );
}
