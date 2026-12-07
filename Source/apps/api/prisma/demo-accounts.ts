// Puts the demo accounts back as the seed made them, on the development database only: demo
// password and roles, unlocked, active, no forced password change, the seed's TOTP. Station
// pairings are cleared too: once one device is paired, the shop accounts open nowhere else
// (RG-USR-09), which looks like a login error while trying the app.
// Run by the atelier (« Remettre les comptes de démonstration ») or
// `pnpm --filter @vente-web/api db:demo-accounts`. Never prints a password.

import { config as loadDotenv } from 'dotenv';

import { createDb } from '../src/db.js';
import { hashSecret } from '../src/services/password-hash.js';
import { USERS } from './seed/data.js';

loadDotenv({ path: new URL('../../../.env', import.meta.url), quiet: true });

async function main(): Promise<void> {
  const url = process.env['DATABASE_URL'];
  if (!url) throw new Error('DATABASE_URL is not set (see Source/.env.example)');
  if (process.env['NODE_ENV'] === 'production')
    throw new Error('Refusing to reset demo accounts in production');

  const db = createDb(url);
  try {
    let reset = 0;
    for (const user of USERS) {
      const { count } = await db.user.updateMany({
        where: { username: user.username },
        data: {
          roles: user.roles,
          passwordHash: await hashSecret(user.password),
          passwordChangeRequired: false,
          failedLoginCount: 0,
          lastFailedAt: null,
          lockedUntil: null,
          isActive: true,
          totpSecret: user.totpSecret ?? null,
          totpPendingSecret: null,
          totpEnabledAt: user.totpSecret ? new Date() : null,
          totpLastStep: null,
        },
      });
      reset += count;
    }
    const { count: unpaired } = await db.station.updateMany({
      where: { pairingHash: { not: null } },
      data: { pairingHash: null, pairedAt: null },
    });
    console.log(
      `::Green::${reset} comptes de démonstration remis, ${unpaired} appairage(s) annulé(s).`,
    );
  } finally {
    await db.$disconnect();
  }
}

await main();
