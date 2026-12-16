import { createHash, generateKeyPairSync, sign } from 'node:crypto';
import { readFileSync, readdirSync, rmSync, writeFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { join, resolve } from 'node:path';
import { pathToFileURL } from 'node:url';

// Vite's own minifier: no dependency to add.
const web = createRequire(resolve(import.meta.dirname, '..', 'apps', 'web', 'package.json'));
const { minifySync } = await import(pathToFileURL(web.resolve('vite')).href);

/**
 * Seals the built API of a package (ADR-0013): its code is made unreadable, then the last day
 * of the trial, the build's date and the digest of every file are signed with a key made for
 * this package and thrown away. `apps/api/src/seal.ts` checks them when the server starts.
 * Returns the public key, written into the API.
 */
export function sealApi(folder, { lastDay, builtAt }) {
  const { publicKey, privateKey } = generateKeyPairSync('ed25519');
  const key = publicKey.export({ format: 'der', type: 'spki' }).toString('base64url');

  const reader = join(folder, 'seal.js');
  const unsealed = readFileSync(reader, 'utf8');
  const keyed = unsealed.replace("SEAL_KEY = '';", `SEAL_KEY = '${key}';`);
  if (keyed === unsealed) throw new Error(`Clé du sceau non écrite : ${reader} a changé de forme.`);
  writeFileSync(reader, keyed);

  const files = {};
  const paths = readdirSync(folder, { recursive: true, withFileTypes: true })
    .filter((entry) => entry.isFile())
    .map((entry) => join(entry.parentPath, entry.name));
  for (const path of paths) {
    // What only serves to read or rebuild the code stays with the vendor.
    if (/\.(map|d\.ts|tsbuildinfo)$/.test(path)) {
      rmSync(path);
      continue;
    }
    if (path.endsWith('.js')) {
      const { code, errors } = minifySync(path, readFileSync(path, 'utf8'), { module: true });
      if (errors.length > 0) throw new Error(`${path} : ${errors[0].message}`);
      writeFileSync(path, code.replace(/\n\/\/# sourceMappingURL=.*\s*$/, ''));
    }
    const name = path.slice(folder.length + 1).replaceAll('\\', '/');
    files[name] = createHash('sha256').update(readFileSync(path)).digest('base64url');
  }
  const body = Buffer.from(JSON.stringify({ lastDay, builtAt, files })).toString('base64url');
  const signature = sign(null, Buffer.from(body), privateKey).toString('base64url');
  writeFileSync(join(folder, 'sceau'), `${body}.${signature}`);
  return key;
}
