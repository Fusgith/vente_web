import { afterEach, beforeEach, describe, expect, it } from 'vitest';

import type { TrialOptions } from '../src/plugins/trial.js';
import { TEST_DATABASE_URL } from './db.js';
import { createTestApp, request, type TestApp } from './helpers.js';

const LAST_DAY = '2026-11-30';
const EXPIRES = '2026-11-30T23:59:59+03:00';
const DAY = 24 * 60 * 60 * 1000;
const BUILT = '2026-11-01T05:00:00.000Z';
const sealed = (lastDay: string | null, builtAt = BUILT) => ({ lastDay, builtAt, files: {} });

describe.skipIf(!TEST_DATABASE_URL)('trial version (T-105, ADR-0012)', () => {
  let t: TestApp;
  let now: Date;
  const START = new Date('2026-11-01T08:00:00+03:00');
  const status = async () => (await request(t.app, 'GET', '/api/v1/trial')).json();
  const me = async () => request(t.app, 'GET', '/api/v1/auth/me');

  beforeEach(async () => {
    now = START;
    t = await createTestApp({}, { trial: { seal: sealed(LAST_DAY), now: () => now } });
    await t.reset();
  });
  afterEach(() => t.close());

  it('runs at once, with nothing to enter, until the end of its last day', async () => {
    expect(await status()).toEqual({ state: 'running', expires: EXPIRES });
    // Not locked: the session check answers.
    expect((await me()).statusCode).toBe(401);

    now = new Date('2026-11-30T23:59:00+03:00');
    expect(await status()).toEqual({ state: 'running', expires: EXPIRES });
  });

  it('locks the API but the lock screen and the probe once ended', async () => {
    now = new Date('2026-12-01T00:00:01+03:00');
    expect(await status()).toEqual({ state: 'ended', expires: EXPIRES });
    const refused = await me();
    expect(refused.statusCode).toBe(403);
    expect(refused.json()).toMatchObject({ code: 'TRIAL_ENDED' });
    expect((await request(t.app, 'GET', '/healthz')).statusCode).toBe(200);
  });

  it('locks a server whose clock was turned back, until it is set right (H83)', async () => {
    now = new Date(START.getTime() + 20 * DAY);
    expect(await status()).toMatchObject({ state: 'running' });

    now = START;
    expect(await status()).toMatchObject({ state: 'clock' });
    expect((await me()).statusCode).toBe(403);

    now = new Date(START.getTime() + 20 * DAY + 60_000);
    expect(await status()).toMatchObject({ state: 'running' });
  });
});

describe.skipIf(!TEST_DATABASE_URL)('unlimited version (T-108, ADR-0013)', () => {
  const open: TestApp[] = [];
  const at = (days: number) => new Date(Date.parse(BUILT) + days * DAY);
  /** A server started on a PC some days after the build, on the shop's one database. */
  const start = async (trial: TrialOptions | undefined, days = 0) => {
    const t = await createTestApp({}, trial ? { trial: { now: () => at(days), ...trial } } : {});
    if (open.length === 0) await t.reset();
    open.push(t);
    const status = (await request(t.app, 'GET', '/api/v1/trial')).json();
    const api = await request(t.app, 'GET', '/api/v1/auth/me');
    return { ...status, locked: api.statusCode === 403 };
  };
  const unlimited = { state: 'unlimited', expires: null, locked: false };
  const seal = sealed(null);

  afterEach(async () => {
    for (const t of open.splice(0)) await t.close();
  });

  it('locks nothing from the sources, in development', async () => {
    expect(await start(undefined)).toEqual(unlimited);
  });

  it('takes the PC it is installed on, and stays there for good', async () => {
    expect(await start({ seal, machine: 'shop' }, 3)).toEqual(unlimited);
    expect(await start({ seal, machine: 'shop' }, 900)).toEqual(unlimited);
    // Its own PC never locks over a clock without a battery.
    expect(await start({ seal, machine: 'shop' }, -900)).toEqual(unlimited);
  });

  it('runs 15 days on another PC, then locks, until a new build is installed (H85)', async () => {
    await start({ seal, machine: 'shop' }, 3);
    const copy = { seal, machine: 'copy' };
    const expires = at(5 + 15).toISOString();
    expect(await start(copy, 5)).toEqual({ state: 'other-pc', expires, locked: false });
    expect(await start(copy, 19)).toEqual({ state: 'other-pc', expires, locked: false });
    expect(await start(copy, 21)).toEqual({ state: 'other-pc-ended', expires, locked: true });
    expect(await start(copy, 6)).toEqual({ state: 'clock', expires, locked: true });
    expect(await start({ seal, machine: 'shop' }, 22)).toEqual(unlimited);

    const rebuilt = sealed(null, at(22).toISOString());
    expect(await start({ seal: rebuilt, machine: 'copy' }, 23)).toEqual(unlimited);
    expect(await start({ seal: rebuilt, machine: 'shop' }, 24)).toMatchObject({
      state: 'other-pc',
    });
  });

  it('is not claimed by a copy once its own PC took the update', async () => {
    await start({ seal, machine: 'shop' }, 3);
    const update = sealed(null, at(40).toISOString());
    expect(await start({ seal: update, machine: 'shop' }, 41)).toEqual(unlimited);
    expect(await start({ seal: update, machine: 'copy' }, 42)).toMatchObject({ state: 'other-pc' });
  });

  it('is to install within 30 days of its build, by a right clock (H85)', async () => {
    expect(await start({ seal, machine: 'late' }, 31)).toMatchObject({ state: 'other-pc' });
    expect(await start({ seal, machine: 'other' }, -2)).toMatchObject({ state: 'clock' });
  });

  it('never locks a PC that cannot be told apart', async () => {
    expect(await start({ seal, machine: null }, 100)).toEqual(unlimited);
  });

  it('locks a package whose files were changed', async () => {
    expect(await start({ seal: 'altered' })).toEqual({
      state: 'altered',
      expires: null,
      locked: true,
    });
  });
});
