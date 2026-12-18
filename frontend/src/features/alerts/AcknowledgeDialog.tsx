import { useAcknowledgeAlert } from '../../api/queries/alertDetail';
import { NoteDialog } from './NoteDialog';
import { acknowledgeSchema } from './noteSchemas';

/** "I have seen it and I am on it." Any role; the note is optional. */
export function AcknowledgeDialog({
  alertId,
  open,
  onClose,
}: {
  alertId: number;
  open: boolean;
  onClose: () => void;
}) {
  const mutation = useAcknowledgeAlert(alertId);
  return (
    <NoteDialog
      open={open}
      onClose={onClose}
      title="Acknowledge alert"
      description="Tells the team someone is on it. The alert stays open until a manager resolves it or the condition clears."
      submitLabel="Acknowledge"
      noteLabel="Note (optional)"
      placeholder="e.g. Checking the compressor now"
      schema={acknowledgeSchema}
      mutation={mutation}
    />
  );
}
