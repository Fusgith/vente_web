import type { TrialStatus } from '@vente-web/shared';
import type { FastifyPluginAsync } from 'fastify';

/** The lock screen's route, open without an account even once the trial ended (ADR-0012). */
export const trialRoutes: FastifyPluginAsync = async (app) => {
  app.get('/trial', async (): Promise<TrialStatus> => app.trialStatus());
};
