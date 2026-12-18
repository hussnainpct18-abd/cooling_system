import { zodResolver } from '@hookform/resolvers/zod';
import type { UseMutationResult } from '@tanstack/react-query';
import { useEffect } from 'react';
import { useForm } from 'react-hook-form';
import type { z } from 'zod';
import { isApiError } from '../../api/errors';
import type { AlertDetail } from '../../api/types';
import { FormDialog } from '../../components/ui/Dialog';
import { TextArea } from '../../components/ui/TextArea';
import { NOTE_MAX, type NoteForm } from './noteSchemas';

/**
 * The shared form of AcknowledgeDialog and ResolveDialog: one note field, checked by zod first and by the
 * API second. A 400 from the API puts its field errors under the field and keeps the dialog open; any
 * other error closes it (the mutation already rolled back and showed a toast).
 */
export function NoteDialog({
  open,
  onClose,
  title,
  description,
  submitLabel,
  noteLabel,
  placeholder,
  schema,
  mutation,
}: {
  open: boolean;
  onClose: () => void;
  title: string;
  description: string;
  submitLabel: string;
  noteLabel: string;
  placeholder: string;
  schema: z.ZodType<NoteForm, NoteForm>;
  mutation: UseMutationResult<AlertDetail, Error, { note: string }, unknown>;
}) {
  const {
    register,
    handleSubmit,
    reset,
    setError,
    watch,
    formState: { errors },
  } = useForm<NoteForm>({ resolver: zodResolver(schema), defaultValues: { note: '' } });

  useEffect(() => {
    if (open) reset({ note: '' });
  }, [open, reset]);

  const submit = handleSubmit(async ({ note }) => {
    try {
      await mutation.mutateAsync({ note });
      onClose();
    } catch (error) {
      if (isApiError(error) && error.status === 400 && error.fieldErrors['note']?.[0]) {
        setError('note', { message: error.fieldErrors['note'][0] });
        return;
      }
      onClose();
    }
  });

  return (
    <FormDialog
      open={open}
      title={title}
      description={description}
      submitLabel={submitLabel}
      busy={mutation.isPending}
      onCancel={onClose}
      onSubmit={(e) => void submit(e)}
    >
      <TextArea
        label={noteLabel}
        placeholder={placeholder}
        maxLength={NOTE_MAX}
        length={watch('note').length}
        error={errors.note?.message}
        data-autofocus
        {...register('note')}
      />
    </FormDialog>
  );
}
