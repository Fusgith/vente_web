import { networkInterfaces } from 'node:os';

import {
  FIRST_ADMIN_USERNAME,
  type AccessOrigin,
  type FirstPasswordState,
} from '@vente-web/shared';

import type { Db } from '../db.js';
import { AppError } from '../errors.js';
import { recordAudit, type AuditTx } from './audit.js';
import { hashSecret } from './password-hash.js';

/** `::ffff:192.168.1.20` and `fe80::1%12` name the same address as their bare form. */
const bareAddress = (ip: string) => ip.replace(/^::ffff:/i, '').replace(/%.*$/, '');

/** Whether a request comes from the server PC itself, by loopback or by its own network address. */
export function isThisComputer(ip: string): boolean {
  const address = bareAddress(ip);
  if (address === '::1' || address.startsWith('127.')) return true;
  return Object.values(networkInterfaces()).some((cards) =>
    cards?.some((card) => bareAddress(card.address) === address),
  );
}

/** The account the installation created, as long as nobody can log in as an admin (H95). */
async function waitingAdmin(tx: AuditTx): Promise<{ id: string } | null> {
  const active = { isActive: true, roles: { has: 'admin' as const } };
  const open = await tx.user.count({ where: { ...active, passwordHash: { not: null } } });
  if (open > 0) return null;
  return tx.user.findFirst({
    where: { ...active, username: FIRST_ADMIN_USERNAME, passwordHash: null },
    select: { id: true },
  });
}

/** What the login screen shows (H95); from outside the shop, nothing is ever told. */
export async function firstPasswordState(
  db: Db,
  origin: AccessOrigin,
  ip: string,
): Promise<FirstPasswordState> {
  if (origin === 'REMOTE' || !(await waitingAdmin(db))) return 'done';
  return isThisComputer(ip) ? 'here' : 'elsewhere';
}

/**
 * The first admin chooses their password when the application first opens (H95). Whoever does it
 * owns the shop's accounts: only the server PC may, where the installer just worked, and once.
 */
export async function chooseFirstPassword(
  db: Db,
  password: string,
  origin: AccessOrigin,
  ip: string,
): Promise<void> {
  const closed = new AppError(403, 'FIRST_PASSWORD_CLOSED');
  if ((await firstPasswordState(db, origin, ip)) !== 'here') throw closed;
  const passwordHash = await hashSecret(password);
  await db.$transaction(async (tx) => {
    const admin = await waitingAdmin(tx);
    if (!admin) throw closed;
    // Checked and written in one statement: two open windows, one password.
    const { count } = await tx.user.updateMany({
      where: { id: admin.id, passwordHash: null },
      data: { passwordHash },
    });
    if (count === 0) throw closed;
    await recordAudit(tx, {
      userId: admin.id,
      activeRole: 'admin',
      origin,
      action: 'user.password_set',
      entityType: 'user',
      entityId: admin.id,
      before: { hasPassword: false },
      after: { hasPassword: true },
      reason: 'first_password',
    });
  });
}
