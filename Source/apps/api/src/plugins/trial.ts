import { isLocked, type TrialStatus } from '@vente-web/shared';
import fp from 'fastify-plugin';
import { z } from 'zod';

import { AppError } from '../errors.js';
import { packageSeal, type Seal } from '../seal.js';
import { machineId } from '../services/machine.js';

/** Setting row with what the server of a delivered version saw (H83, H85). */
export const TRIAL_SETTING = 'trial';
/** Each request reads a status at most this old. */
const CACHE_MS = 60_000;
/** The latest moment seen moves forward at most once an hour: one write, not one per request. */
const LAST_SEEN_STEP_MS = 60 * 60 * 1000;
const DAY_MS = 24 * 60 * 60 * 1000;
/** A clock this far behind the latest moment the server saw has been turned back (H83). */
const CLOCK_TOLERANCE_MS = DAY_MS;
/** An unlimited version takes the PC it is first installed on, this long after its build (H85). */
const INSTALL_MS = 30 * DAY_MS;
/** On any other PC it runs this long, the time to ask the vendor for a new build (H85). */
const OTHER_PC_MS = 15 * DAY_MS;
/** The only API path open while the application is locked: the lock screen's. */
const OPEN_PATH = '/api/v1/trial';

const storedSchema = z.object({
  lastSeen: z.iso.datetime().optional(),
  /** The PC the unlimited version belongs to, and the build that was installed on it. */
  machine: z.string().optional(),
  builtAt: z.iso.datetime().optional(),
  /** Another PC it was started on, and since when. */
  other: z.object({ machine: z.string(), since: z.iso.datetime() }).optional(),
});
type Stored = z.infer<typeof storedSchema>;

const UNLIMITED: TrialStatus = { state: 'unlimited', expires: null };

export interface TrialOptions {
  /** Tests bring their own seal, PC and clock; those of the package and the server otherwise. */
  seal?: Seal | 'altered' | null;
  machine?: string | null;
  now?: () => Date;
}

declare module 'fastify' {
  interface FastifyInstance {
    trialStatus(): Promise<TrialStatus>;
  }
}

/**
 * Trial version (ADR-0012, T-105) and unlimited version kept to one PC (ADR-0013, T-108): once
 * locked, the whole API but the lock screen's route answers TRIAL_ENDED.
 */
export const trialPlugin = fp<TrialOptions>(
  async (app, options) => {
    const seal = options.seal === undefined ? packageSeal() : options.seal;
    if (seal === null) {
      app.decorate('trialStatus', async () => UNLIMITED);
      return;
    }
    const machine = options.machine === undefined ? machineId() : options.machine;
    const now = options.now ?? (() => new Date());

    const read = async (): Promise<Stored> => {
      const row = await app.db.setting.findUnique({
        where: { key: TRIAL_SETTING },
        select: { value: true },
      });
      return storedSchema.safeParse(row?.value).data ?? {};
    };
    const save = async (value: Stored) => {
      await app.db.setting.upsert({
        where: { key: TRIAL_SETTING },
        create: { key: TRIAL_SETTING, value },
        update: { value },
      });
    };
    /** Keeps the latest moment seen; whether the clock was turned back since (H83). */
    const turnedBack = async (stored: Stored, at: Date) => {
      const ahead =
        stored.lastSeen === undefined ? Infinity : at.getTime() - Date.parse(stored.lastSeen);
      if (ahead > LAST_SEEN_STEP_MS) await save({ ...stored, lastSeen: at.toISOString() });
      return ahead < -CLOCK_TOLERANCE_MS;
    };

    const checkTrial = async (lastDay: string, at: Date): Promise<TrialStatus> => {
      // The shop's day, in Madagascar.
      const expires = `${lastDay}T23:59:59+03:00`;
      if (await turnedBack(await read(), at)) return { state: 'clock', expires };
      return { state: at.getTime() > Date.parse(expires) ? 'ended' : 'running', expires };
    };

    const checkMachine = async (pc: string, builtAt: string, at: Date): Promise<TrialStatus> => {
      const stored = await read();
      const built = Date.parse(builtAt);
      const newBuild = stored.builtAt === undefined || Date.parse(stored.builtAt) < built;
      const inTime = at.getTime() <= built + INSTALL_MS;
      if (stored.machine === pc) {
        // An update of the shop's own PC: that build is used up, a copy cannot claim it.
        if (newBuild) await save({ ...stored, builtAt });
        return UNLIMITED;
      }
      // Before its own build: the clock is wrong, and would stretch the time to install.
      if (at.getTime() < built - CLOCK_TOLERANCE_MS) return { state: 'clock', expires: null };
      if (newBuild && inTime) {
        await save({ machine: pc, builtAt });
        return UNLIMITED;
      }
      const other =
        stored.other?.machine === pc ? stored.other : { machine: pc, since: at.toISOString() };
      const end = Date.parse(other.since) + OTHER_PC_MS;
      const expires = new Date(end).toISOString();
      if (await turnedBack({ ...stored, other }, at)) return { state: 'clock', expires };
      return { state: at.getTime() > end ? 'other-pc-ended' : 'other-pc', expires };
    };

    const check = async (at: Date): Promise<TrialStatus> => {
      if (seal === 'altered') return { state: 'altered', expires: null };
      if (seal.lastDay !== null) return checkTrial(seal.lastDay, at);
      return machine === null ? UNLIMITED : checkMachine(machine, seal.builtAt, at);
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
      if (isLocked((await status()).state)) throw new AppError(403, 'TRIAL_ENDED');
    });
  },
  { name: 'trial', dependencies: ['db'] },
);
