import { z } from 'zod';

/** The login screen announces the end of a trial this many days ahead (H82). */
export const TRIAL_NOTICE_DAYS = 7;

/**
 * Where the delivered version stands (ADR-0012, ADR-0013): `unlimited`, a trial still
 * `running`, an unlimited version started on an `other-pc` than its own, or why the
 * application is locked: the trial `ended`, the time left on that other PC too
 * (`other-pc-ended`), the server's `clock` was turned back (H83), its files were `altered`.
 */
export const trialStateSchema = z.enum([
  'unlimited',
  'running',
  'other-pc',
  'ended',
  'other-pc-ended',
  'clock',
  'altered',
]);
export type TrialState = z.infer<typeof trialStateSchema>;
export type LockedState = Exclude<TrialState, 'unlimited' | 'running' | 'other-pc'>;

export function isLocked(state: TrialState): state is LockedState {
  return state !== 'unlimited' && state !== 'running' && state !== 'other-pc';
}

export const trialStatusSchema = z.object({
  state: trialStateSchema,
  /** When the application locks (ISO instant); null when nothing is counted. */
  expires: z.string().nullable(),
});
export type TrialStatus = z.infer<typeof trialStatusSchema>;
