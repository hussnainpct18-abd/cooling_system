import { z } from 'zod';

/** Same limit as the API (AcknowledgeAlertRequestValidator.MaxNoteLength = 500). */
export const NOTE_MAX = 500;

export const acknowledgeSchema = z.object({
  note: z.string().max(NOTE_MAX, `The note is at most ${NOTE_MAX} characters.`),
});

/** The API refuses an empty or blank note (ResolveAlertRequestValidator); the form checks it first. */
export const resolveSchema = z.object({
  note: z
    .string()
    .trim()
    .min(1, 'A note is required to resolve an alert.')
    .max(NOTE_MAX, `The note is at most ${NOTE_MAX} characters.`),
});

export type NoteForm = z.infer<typeof acknowledgeSchema>;
