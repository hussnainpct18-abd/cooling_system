import { useState } from 'react';
import { isApiError } from '../../api/errors';
import { useChangeRoomStatus } from '../../api/queries/rooms';
import type { Room, RoomStatus } from '../../api/types';
import { FormDialog } from '../../components/ui/Dialog';
import { Select } from '../../components/ui/Select';
import { TextArea } from '../../components/ui/TextArea';
import { useOnOpen } from '../../lib/useOnOpen';
import { ROOM_STATUSES, STATUS_EXPLANATION } from './roomFormat';

const NOTE_MAX = 300; // same as ChangeRoomStatusRequestValidator

/** Administrator: Active / Maintenance / Offline, with what the backend will do spelled out before confirming. */
export function ChangeStatusDialog({
  room,
  open,
  onClose,
}: {
  room: Room;
  open: boolean;
  onClose: () => void;
}) {
  const mutation = useChangeRoomStatus(room.id);
  const [status, setStatus] = useState<RoomStatus>(room.status);
  const [note, setNote] = useState('');
  const [error, setError] = useState<string>();

  useOnOpen(open, () => {
    setStatus(room.status === 'Active' ? 'Maintenance' : 'Active');
    setNote('');
    setError(undefined);
  });

  const openAlerts = room.openCritical + room.openWarning;
  const leaving = room.status === 'Active' && status !== 'Active';

  return (
    <FormDialog
      open={open}
      title={`Change status · ${room.code}`}
      description={`Now: ${room.status}.`}
      submitLabel={status === room.status ? 'No change' : `Set ${status}`}
      busy={mutation.isPending}
      onCancel={onClose}
      dirty={note.length > 0}
      error={error}
      onSubmit={(event) => {
        event.preventDefault();
        if (status === room.status) return onClose();
        mutation.mutate(
          { status, note: note.trim() || null },
          {
            onSuccess: onClose,
            onError: (e) =>
              setError(
                isApiError(e) && e.status === 409
                  ? 'The rule engine is running right now. Try again in a moment.'
                  : isApiError(e)
                    ? e.userMessage
                    : 'Could not change the status.',
              ),
          },
        );
      }}
    >
      <Select
        label="New status"
        value={status}
        options={ROOM_STATUSES.map((s) => ({ value: s, label: s }))}
        onChange={(value) => setStatus(value as RoomStatus)}
      />
      <p className="text-sm">{STATUS_EXPLANATION[status]}</p>
      {leaving && openAlerts > 0 && (
        <p className="text-sm font-semibold text-warning">
          {openAlerts} open alert(s) in this room will be resolved.
        </p>
      )}
      <TextArea
        label="Note (optional, kept in the alert history)"
        maxLength={NOTE_MAX}
        length={note.length}
        value={note}
        onChange={(e) => setNote(e.target.value)}
      />
    </FormDialog>
  );
}
