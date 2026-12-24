import { FIRST_ADMIN_USERNAME } from '@vente-web/shared';

import type { Db } from '../db.js';
import { AppError } from '../errors.js';
import { recordAudit } from './audit.js';

export type BootstrapAdminResult = { created: true; userId: string } | { created: false };

/**
 * The shop's first admin (T-016c): created once, while no active admin exists, always as
 * `admin` and without a password: they choose it when the application first opens on the server PC
 * (H95, `first-password.ts`). Afterwards accounts are the admin's work; this command does nothing.
 * A system event: nobody is logged in to author it (RG-AUD-01).
 */
export async function bootstrapAdmin(
  db: Db,
  input: { fullName: string },
): Promise<BootstrapAdminResult> {
  return db.$transaction(async (tx) => {
    const admins = await tx.user.count({ where: { isActive: true, roles: { has: 'admin' } } });
    if (admins > 0) return { created: false };
    const taken = await tx.user.findUnique({ where: { username: FIRST_ADMIN_USERNAME } });
    if (taken) throw new AppError(409, 'USERNAME_TAKEN');
    const account = {
      username: FIRST_ADMIN_USERNAME,
      fullName: input.fullName,
      roles: ['admin' as const],
      ticketLetter: null,
      isActive: true,
    };
    const user = await tx.user.create({ data: account });
    await recordAudit(tx, {
      action: 'user.created',
      entityType: 'user',
      entityId: user.id,
      after: { ...account, hasPassword: false },
      reason: 'bootstrap',
    });
    return { created: true, userId: user.id };
  });
}
