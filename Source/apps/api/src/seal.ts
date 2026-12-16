import { createHash, createPublicKey, verify } from 'node:crypto';
import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

import { z } from 'zod';

/** Next to the built API; written with the key below by `scripts/sceller.mjs` (ADR-0013). */
const SEAL_FILE = 'sceau';
/** Public key (SPKI DER, base64url) of this package; its private half was never kept. */
const SEAL_KEY = '';

const sealSchema = z.object({
  /** The last day (YYYY-MM-DD, included) of a trial version, null for the unlimited one. */
  lastDay: z.iso.date().nullable(),
  builtAt: z.iso.datetime(),
  /** SHA-256 of every file of the built API, by its path. */
  files: z.record(z.string(), z.string()),
});
export type Seal = z.infer<typeof sealSchema>;

/**
 * What the vendor sealed into this package, or `altered` when one of its files was changed
 * since (ADR-0013). null for the sources: development and the tests never lock.
 */
export function packageSeal(): Seal | 'altered' | null {
  const here = fileURLToPath(import.meta.url);
  return here.endsWith('.ts') ? null : readSeal(dirname(here), SEAL_KEY);
}

export function readSeal(folder: string, key: string): Seal | 'altered' {
  try {
    const [body = '', signature = ''] = readFileSync(join(folder, SEAL_FILE), 'utf8').split('.');
    const publicKey = createPublicKey({
      key: Buffer.from(key, 'base64url'),
      format: 'der',
      type: 'spki',
    });
    if (!verify(null, Buffer.from(body), publicKey, Buffer.from(signature, 'base64url'))) {
      return 'altered';
    }
    const seal = sealSchema.parse(JSON.parse(Buffer.from(body, 'base64url').toString('utf8')));
    const intact = Object.entries(seal.files).every(
      ([file, digest]) =>
        createHash('sha256')
          .update(readFileSync(join(folder, file)))
          .digest('base64url') === digest,
    );
    return intact ? seal : 'altered';
  } catch {
    // No seal, an unreadable one or a missing file: nothing the vendor delivered.
    return 'altered';
  }
}
