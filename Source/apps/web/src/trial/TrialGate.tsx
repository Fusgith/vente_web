import type { TrialStatus } from '@vente-web/shared';
import { useCallback, useEffect, useState, type ReactNode } from 'react';

import { TRIAL_ENDED_EVENT } from '../api/client.js';
import { trialApi } from '../api/trial.js';
import { TrialContext } from './context.js';
import { TrialScreen } from './TrialScreen.js';

/**
 * Every screen of the application sits behind the end of a trial version (T-105, ADR-0012).
 * A failed check lets the screen through, which reports its own network errors.
 */
export function TrialGate({ children }: { children: ReactNode }) {
  // undefined while the first answer is awaited: the API answers fast on the shop's network.
  const [status, setStatus] = useState<TrialStatus | null | undefined>(undefined);

  const check = useCallback(() => {
    trialApi.status().then(setStatus, () => setStatus(null));
  }, []);

  useEffect(() => {
    check();
    window.addEventListener(TRIAL_ENDED_EVENT, check);
    return () => window.removeEventListener(TRIAL_ENDED_EVENT, check);
  }, [check]);

  if (status === undefined) return null;
  if (status?.state === 'ended' || status?.state === 'clock') {
    return <TrialScreen reason={status.state} onRetry={check} />;
  }
  return <TrialContext.Provider value={status}>{children}</TrialContext.Provider>;
}
