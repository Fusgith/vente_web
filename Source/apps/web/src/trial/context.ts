import { TRIAL_NOTICE_DAYS, type TrialStatus } from '@vente-web/shared';
import { createContext, useContext } from 'react';

/** null when the server did not answer. */
export const TrialContext = createContext<TrialStatus | null>(null);

export function useTrial(): TrialStatus | null {
  return useContext(TrialContext);
}

const DAY_MS = 24 * 60 * 60 * 1000;

/** Days left of a trial in its last week (H82), counting today; null otherwise. */
export function trialDaysLeft(status: TrialStatus | null, now = Date.now()): number | null {
  if (status?.state !== 'running' || status.expires === null) return null;
  const days = Math.ceil((Date.parse(status.expires) - now) / DAY_MS);
  return days <= TRIAL_NOTICE_DAYS ? Math.max(days, 1) : null;
}
