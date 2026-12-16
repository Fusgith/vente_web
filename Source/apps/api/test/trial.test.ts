import { afterEach, beforeEach, describe, expect, it } from 'vitest';

import { TEST_DATABASE_URL } from './db.js';
import { createTestApp, request, type TestApp } from './helpers.js';

const LAST_DAY = '2026-11-30';
const EXPIRES = '2026-11-30T23:59:59+03:00';
const DAY = 24 * 60 * 60 * 1000;

describe.skipIf(!TEST_DATABASE_URL)('trial version (T-105, ADR-0012)', () => {
  let t: TestApp;
  let now: Date;
  const START = new Date('2026-11-01T08:00:00+03:00');
  const status = async () => (await request(t.app, 'GET', '/api/v1/trial')).json();
  const me = async () => request(t.app, 'GET', '/api/v1/auth/me');

  beforeEach(async () => {
    now = START;
    t = await createTestApp({}, { trial: { lastDay: LAST_DAY, now: () => now } });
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

describe.skipIf(!TEST_DATABASE_URL)('unlimited version (T-105)', () => {
  let t: TestApp;
  beforeEach(async () => {
    t = await createTestApp();
  });
  afterEach(() => t.close());

  it('locks nothing', async () => {
    expect((await request(t.app, 'GET', '/api/v1/trial')).json()).toEqual({
      state: 'unlimited',
      expires: null,
    });
    expect((await request(t.app, 'GET', '/api/v1/auth/me')).statusCode).toBe(401);
  });
});
