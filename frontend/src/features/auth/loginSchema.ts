import { z } from 'zod';

/** Same limits as the API's LoginRequestValidator (max 50 / 200), so the form catches them first. */
export const loginSchema = z.object({
  username: z.string().trim().min(1, 'Enter your username.').max(50, 'Username is at most 50 characters.'),
  password: z.string().min(1, 'Enter your password.').max(200, 'Password is at most 200 characters.'),
});

export type LoginForm = z.infer<typeof loginSchema>;
