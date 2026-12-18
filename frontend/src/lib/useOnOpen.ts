import { useLayoutEffect, useRef } from 'react';

/**
 * Runs `onOpen` once each time a dialog opens (open: false -> true). Forms use it to fill their fields.
 * It deliberately does NOT run again when the data passed to the dialog is refetched while it is open
 * (window focus, another tab's change), so what the user typed is never wiped.
 *
 * useLayoutEffect, not useEffect: the form is filled before the browser paints the dialog, so no keystroke
 * can land between "dialog visible" and "form filled" (found by the Playwright tests: a date typed in the
 * first few milliseconds was wiped by the late fill).
 */
export function useOnOpen(open: boolean, onOpen: () => void) {
  const latest = useRef(onOpen);
  latest.current = onOpen;
  useLayoutEffect(() => {
    if (open) latest.current();
  }, [open]);
}
