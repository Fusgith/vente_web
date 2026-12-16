import { trialStatusSchema, type TrialStatus } from '@vente-web/shared';

import { apiRequest, parseResponse } from './client.js';

/** Trial or unlimited version (T-105, ADR-0012): read without an account. */
export const trialApi = {
  async status(): Promise<TrialStatus> {
    return parseResponse(trialStatusSchema, await apiRequest('/trial'));
  },
};
