import { networkInterfaces } from 'node:os';

import { afterAll, beforeAll, beforeEach, describe, expect, it } from 'vitest';

import { bootstrapAdmin } from '../src/services/admin-bootstrap.js';
import { isThisComputer } from '../src/services/first-password.js';
import { generateTotpCode } from '../src/services/totp.js';
import { TEST_DATABASE_URL } from './db.js';
import {
  auditActions,
  auditEntries,
  createTestApp,
  createUser,
  login,
  loginOk,
  request,
  type TestApp,
} from './helpers.js';

const TOTP_SECRET = 'JBSWY3DPEHPK3PXPJBSWY3DPEHPK3PXP';
const SET_BY_ADMIN = 'Given-by-adm1!';
const CHOSEN = 'Mine-only-42!';

describe.skipIf(!TEST_DATABASE_URL)('a password set by the admin (H20, T-016c)', () => {
  let t: TestApp;
  let adminCookie: string;
  let mgr: { id: string };

  beforeAll(async () => {
    t = await createTestApp();
  });
  afterAll(() => t.close());
  beforeEach(async () => {
    await t.reset();
    await createUser(t.db, { username: 'adm', roles: ['admin'], password: 'Admin-1234!' });
    mgr = await createUser(t.db, { username: 'mgr', roles: ['manager'], totpSecret: TOTP_SECRET });
    adminCookie = (
      await loginOk(t.app, { username: 'adm', role: 'admin', password: 'Admin-1234!' })
    ).cookie;
    const set = await request(t.app, 'PUT', `/api/v1/users/${mgr.id}/password`, {
      cookie: adminCookie,
      body: { password: SET_BY_ADMIN },
    });
    expect(set.statusCode).toBe(204);
  });

  const account = async () =>
    (await request(t.app, 'GET', '/api/v1/users', { cookie: adminCookie }))
      .json()
      .users.find((user: { id: string }) => user.id === mgr.id);
  const asMgr = (input: { password: string; newPassword?: string }) =>
    login(t.app, { username: 'mgr', role: 'manager', ...input });

  it('is replaced by the user’s own at the next login, audited', async () => {
    expect(await account()).toMatchObject({ hasPassword: true, passwordChangeRequired: true });

    const asked = await asMgr({ password: SET_BY_ADMIN });
    expect([asked.response.statusCode, asked.response.json().code]).toEqual([
      403,
      'AUTH_PASSWORD_CHANGE_REQUIRED',
    ]);
    const same = await asMgr({ password: SET_BY_ADMIN, newPassword: SET_BY_ADMIN });
    expect([same.response.statusCode, same.response.json().code]).toEqual([
      400,
      'AUTH_PASSWORD_UNCHANGED',
    ]);
    // The password was right both times: no failure counted (RG-USR-05).
    const row = await t.db.user.findUniqueOrThrow({ where: { id: mgr.id } });
    expect(row.failedLoginCount).toBe(0);

    const wrong = await asMgr({ password: 'Not-the-one-1', newPassword: CHOSEN });
    expect(wrong.response.statusCode).toBe(401);

    const changed = await asMgr({ password: SET_BY_ADMIN, newPassword: CHOSEN });
    expect(changed.response.statusCode).toBe(200);
    expect(changed.me.session.activeRole).toBe('manager');
    expect(await account()).toMatchObject({ passwordChangeRequired: false });
    expect((await asMgr({ password: SET_BY_ADMIN })).response.statusCode).toBe(401);
    await loginOk(t.app, { username: 'mgr', role: 'manager', password: CHOSEN });

    expect(await auditActions(t.db, mgr.id)).toEqual([
      'user.password_set',
      'auth.login_failed',
      'user.password_set',
      'auth.login_failed',
    ]);
    const own = await t.db.auditLog.findFirstOrThrow({ where: { reason: 'change_required' } });
    expect(own).toMatchObject({
      userId: mgr.id,
      activeRole: 'manager',
      before: { passwordChangeRequired: true },
      after: { passwordChangeRequired: false },
    });
  });

  it('keeps the TOTP code unspent while it asks for the new password, outside the shop (RG-USR-04)', async () => {
    const code = generateTotpCode(TOTP_SECRET);
    const remote = { origin: 'REMOTE' as const, totp: code };
    await t.db.user.update({ where: { id: mgr.id }, data: { roles: ['admin', 'manager'] } });
    const first = await login(t.app, {
      username: 'mgr',
      role: 'admin',
      password: SET_BY_ADMIN,
      ...remote,
    });
    expect(first.response.json().code).toBe('AUTH_PASSWORD_CHANGE_REQUIRED');
    const changed = await login(t.app, {
      username: 'mgr',
      role: 'admin',
      password: SET_BY_ADMIN,
      newPassword: CHOSEN,
      ...remote,
    });
    expect(changed.response.statusCode).toBe(200);
    expect(changed.me.session.authMethod).toBe('PASSWORD_TOTP');
  });

  it('is cleared when the user changes it themselves', async () => {
    await t.db.user.update({ where: { id: mgr.id }, data: { passwordChangeRequired: false } });
    const { cookie } = await loginOk(t.app, {
      username: 'mgr',
      role: 'manager',
      password: SET_BY_ADMIN,
    });
    await t.db.user.update({ where: { id: mgr.id }, data: { passwordChangeRequired: true } });
    const response = await request(t.app, 'PUT', '/api/v1/auth/password', {
      cookie,
      body: { current: SET_BY_ADMIN, password: CHOSEN },
    });
    expect(response.statusCode).toBe(204);
    expect(await account()).toMatchObject({ passwordChangeRequired: false });
  });
});

describe.skipIf(!TEST_DATABASE_URL)('admin:bootstrap, the first admin (T-016c)', () => {
  let t: TestApp;

  beforeAll(async () => {
    t = await createTestApp();
  });
  afterAll(() => t.close());
  beforeEach(() => t.reset());

  const first = { fullName: 'Hery Rakoto' };
  const state = async (options: { origin?: 'LAN' | 'REMOTE'; from?: string } = {}) => {
    const response = await request(t.app, 'GET', '/api/v1/auth/first-password', {
      origin: options.origin ?? 'LAN',
      ...(options.from && { headers: { 'x-forwarded-for': options.from } }),
    });
    return response.json().state;
  };
  const choose = (password: string, from?: string, origin: 'LAN' | 'REMOTE' = 'LAN') =>
    request(t.app, 'POST', '/api/v1/auth/first-password', {
      origin,
      body: { password },
      ...(from && { headers: { 'x-forwarded-for': from } }),
    });

  it('creates « admin » once, without a password: nothing to note down', async () => {
    const result = await bootstrapAdmin(t.db, first);
    if (!result.created) throw new Error('no admin created');
    const row = await t.db.auditLog.findFirstOrThrow({ where: { action: 'user.created' } });
    expect(row).toMatchObject({ userId: null, entityId: result.userId, reason: 'bootstrap' });
    expect(row.after).toMatchObject({ username: 'admin', hasPassword: false });
    expect(await t.db.user.findFirstOrThrow()).toMatchObject({
      username: 'admin',
      fullName: 'Hery Rakoto',
      passwordHash: null,
    });
    const guess = await login(t.app, { username: 'admin', role: 'admin', password: CHOSEN });
    expect(guess.response.statusCode).toBe(401);
    expect(await bootstrapAdmin(t.db, { fullName: 'Other' })).toEqual({ created: false });
    expect(await t.db.user.count()).toBe(1);
  });

  it('lets the server PC choose the first password, once, then log in', async () => {
    const result = await bootstrapAdmin(t.db, first);
    if (!result.created) throw new Error('no admin created');
    expect(await state()).toBe('here');
    expect((await choose('short')).statusCode).toBe(400);
    expect((await choose(CHOSEN)).statusCode).toBe(204);
    expect(await auditEntries(t.db)).toEqual([
      ['user.created', 'bootstrap'],
      ['user.password_set', 'first_password'],
    ]);

    expect(await state()).toBe('done');
    const again = await choose('Someone-else-1!');
    expect([again.statusCode, again.json().code]).toEqual([403, 'FIRST_PASSWORD_CLOSED']);
    await loginOk(t.app, { username: 'admin', role: 'admin', password: CHOSEN });
  });

  it('two windows at once: one password wins', async () => {
    await bootstrapAdmin(t.db, first);
    const codes = await Promise.all([choose(CHOSEN), choose('Someone-else-1!')]);
    expect(codes.map((response) => response.statusCode).sort()).toEqual([204, 403]);
  });

  it('refuses another device of the shop, and says nothing outside it', async () => {
    await bootstrapAdmin(t.db, first);
    expect(await state({ from: '192.0.2.44' })).toBe('elsewhere');
    expect((await choose(CHOSEN, '192.0.2.44')).statusCode).toBe(403);
    expect(await state({ origin: 'REMOTE' })).toBe('done');
    expect((await choose(CHOSEN, undefined, 'REMOTE')).statusCode).toBe(403);
    expect((await t.db.user.findFirstOrThrow()).passwordHash).toBeNull();
  });

  it('stays closed as soon as an admin can log in', async () => {
    await createUser(t.db, { username: 'hery', roles: ['admin'], password: CHOSEN });
    await t.db.user.create({ data: { username: 'admin', fullName: 'Old', roles: ['admin'] } });
    expect(await state()).toBe('done');
    expect((await choose('Someone-else-1!')).statusCode).toBe(403);
  });

  it('never takes over an existing « admin » account', async () => {
    await createUser(t.db, { username: 'admin', roles: ['admin'], isActive: false });
    await expect(bootstrapAdmin(t.db, first)).rejects.toMatchObject({ code: 'USERNAME_TAKEN' });
  });
});

describe('isThisComputer', () => {
  it('knows the loopback and this machine’s own addresses, nothing else', () => {
    const own = Object.values(networkInterfaces()).flatMap((cards) => cards ?? []);
    for (const ip of ['127.0.0.1', '::1', '::ffff:127.0.0.1', ...own.map((c) => c.address)]) {
      expect(isThisComputer(ip), ip).toBe(true);
    }
    expect(isThisComputer('192.0.2.44')).toBe(false);
    expect(isThisComputer('')).toBe(false);
  });
});
