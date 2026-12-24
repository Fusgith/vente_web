import type { FastifyPluginAsync } from 'fastify';

import type { Env } from '../env.js';
import { readStoreLogoFile } from '../services/store-logo.js';

/**
 * The shop's logo on the screens (H94): open without an account, the login screen shows it. It is
 * the picture every customer already gets on an invoice. No logo: an empty answer, not an error.
 */
export const storeLogoRoutes: FastifyPluginAsync<{ env: Env }> = async (app, { env }) => {
  app.get('/store-logo', async (_request, reply) => {
    const logo = await readStoreLogoFile(env.FILES_DIR);
    if (!logo) return reply.code(204).send();
    // Asked again each time: a new installation may bring another logo.
    return reply.type('image/png').header('cache-control', 'no-cache').send(logo);
  });
};
