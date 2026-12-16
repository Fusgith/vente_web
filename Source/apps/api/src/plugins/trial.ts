import type { TrialStatus } from '@vente-web/shared';
import fp from 'fastify-plugin';
import { z } from 'zod';

import { AppError } from '../errors.js';
import { TRIAL_LAST_DAY } from '../trial-end.js';

/** Setting row with the latest moment the server of a trial version saw (H83). */
export const TRIAL_SETTING = 'trial';
/** Each request reads a status at most this old. */
const CACHE_MS = 60_000;
/** The latest moment seen moves forward at most once an hour: one write, not one per request. */
const LAST_SEEN_STEP_MS = 60 * 60 * 1000;
/** A clock this far behind the latest moment the server saw has been turned back (H83). */
const CLOCK_TOLERANCE_MS = 24 * 60 * 60 * 1000;
/** The only API path open while the application is locked: the lock screen's. */
const OPEN_PATH = '/api/v1/trial';

const storedSchema = z.object({ lastSeen: z.iso.datetime() });

export interface TrialOptions {
  /** Tests bring their own last day; the one built into the package otherwise. */
  lastDay?: string | null;
  now?: () => Date;
}

declare module 'fastify' {
  interface FastifyInstance {
    trialStatus(): Promise<TrialStatus>;
  }
}

/**
 * Trial version (ADR-0012, T-105): the day after its last day, the whole API but the lock
 * screen's route answers TRIAL_ENDED. The unlimited version checks nothing.
 */
export const trialPlugin = fp<TrialOptions>(
  async (app, options) => {
    const lastDay = options.lastDay === undefined ? TRIAL_LAST_DAY : options.lastDay;
    if (lastDay === null) {
      app.decorate('trialStatus', async () => ({ state: 'unlimited' as const, expires: null }));
      return;
    }
    // The shop's day, in Madagascar.
    const expires = `${lastDay}T23:59:59+03:00`;
    const end = Date.parse(expires);
    if (Number.isNaN(end)) throw new Error(`Invalid TRIAL_LAST_DAY: ${lastDay}`);
    const now = options.now ?? (() => new Date());

    const check = async (at: Date): Promise<TrialStatus> => {
      const row = await app.db.setting.findUnique({
        where: { key: TRIAL_SETTING },
        select: { value: true },
      });
      const stored = storedSchema.safeParse(row?.value);
      const ahead = stored.success ? at.getTime() - Date.parse(stored.data.lastSeen) : Infinity;
      if (ahead > LAST_SEEN_STEP_MS) {
        const value = { lastSeen: at.toISOString() };
        await app.db.setting.upsert({
          where: { key: TRIAL_SETTING },
          create: { key: TRIAL_SETTING, value },
          update: { value },
        });
      }
      if (ahead < -CLOCK_TOLERANCE_MS) return { state: 'clock', expires };
      return { state: at.getTime() > end ? 'ended' : 'running', expires };
    };

    let cached: { status: TrialStatus; at: number } | null = null;
    const status = async () => {
      const at = now();
      const age = cached === null ? Infinity : at.getTime() - cached.at;
      if (cached !== null && age >= 0 && age < CACHE_MS) return cached.status;
      const fresh = await check(at);
      cached = { status: fresh, at: at.getTime() };
      return fresh;
    };
    app.decorate('trialStatus', status);

    app.addHook('onRequest', async (request) => {
      const path = request.url.split('?', 1)[0] ?? '';
      if (!path.startsWith('/api/') || path === OPEN_PATH) return;
      if ((await status()).state !== 'running') throw new AppError(403, 'TRIAL_ENDED');
    });
  },
  { name: 'trial', dependencies: ['db'] },
);
