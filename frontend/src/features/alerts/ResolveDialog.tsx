import { useResolveAlert } from '../../api/queries/alertDetail';
import { NoteDialog } from './NoteDialog';
import { resolveSchema } from './noteSchemas';

/** Closes the alert. Regional manager or Administrator only (the button is hidden for operators, and the API refuses with 403). */
export function ResolveDialog({
  alertId,
  open,
  onClose,
}: {
  alertId: number;
  open: boolean;
  onClose: () => void;
}) {
  const mutation = useResolveAlert(alertId);
  return (
    <NoteDialog
      open={open}
      onClose={onClose}
      title="Resolve alert"
      description="Say what was done. The note is kept in the audit trail."
      submitLabel="Resolve"
      noteLabel="What was done (required)"
      placeholder="e.g. Door seal replaced, room back at -20 °C"
      schema={resolveSchema}
      mutation={mutation}
    />
  );
}
