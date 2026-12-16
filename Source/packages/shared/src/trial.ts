import { z } from 'zod';

/** The login screen announces the end of a trial this many days ahead (H82). */
export const TRIAL_NOTICE_DAYS = 7;

/**
 * Where the delivered version stands (ADR-0012): `unlimited`, a trial still `running`, or why
 * the application is locked: the trial `ended`, or the server's `clock` was turned back (H83).
 */
export const trialStateSchema = z.enum(['unlimited', 'running', 'ended', 'clock']);
export type TrialState = z.infer<typeof trialStateSchema>;

export const trialStatusSchema = z.object({
  state: trialStateSchema,
  /** End of the trial's last day (ISO instant); null for the unlimited version. */
  expires: z.string().nullable(),
});
export type TrialStatus = z.infer<typeof trialStatusSchema>;
