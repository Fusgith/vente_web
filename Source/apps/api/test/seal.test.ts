import { cpSync, mkdtempSync, readFileSync, readdirSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';

import { afterEach, beforeEach, describe, expect, it } from 'vitest';

import { packageSeal, readSeal } from '../src/seal.js';
// @ts-expect-error -- a build script in plain JavaScript
import { sealApi } from '../../../scripts/sceller.mjs';

const BUILT = '2026-12-17T08:00:00.000Z';

describe('the sealed package (T-108, ADR-0013)', () => {
  let folder: string;
  let key: string;
  const file = (name: string) => join(folder, name);
  const change = (name: string, from: string, to: string) => {
    const text = readFileSync(file(name), 'utf8');
    expect(text).toContain(from);
    writeFileSync(file(name), text.replace(from, to));
  };

  beforeEach(() => {
    folder = mkdtempSync(join(tmpdir(), 'sceau-'));
    writeFileSync(file('seal.js'), "const SEAL_KEY = '';\nexport const key = SEAL_KEY;\n");
    writeFileSync(
      file('app.js'),
      '// why\nexport const limit = 5;\n//# sourceMappingURL=app.js.map\n',
    );
    writeFileSync(file('app.js.map'), '{}');
    key = sealApi(folder, { lastDay: '2027-01-16', builtAt: BUILT }) as string;
  });
  afterEach(() => rmSync(folder, { recursive: true, force: true }));

  it('gives back the last day and the build date', () => {
    expect(readSeal(folder, key)).toMatchObject({ lastDay: '2027-01-16', builtAt: BUILT });
  });

  it('carries its key, and neither comments nor source maps', () => {
    expect(readFileSync(file('seal.js'), 'utf8')).toContain(key);
    expect(readFileSync(file('app.js'), 'utf8')).not.toMatch(/why|sourceMappingURL/);
    expect(readdirSync(folder).sort()).toEqual(['app.js', 'sceau', 'seal.js']);
  });

  it('sees a changed file, a removed one, another date and another key', () => {
    const intact = `${folder}-intact`;
    cpSync(folder, intact, { recursive: true });
    try {
      change('app.js', '5', '9');
      expect(readSeal(folder, key)).toBe('altered');
      rmSync(file('app.js'));
      expect(readSeal(folder, key)).toBe('altered');
      cpSync(intact, folder, { recursive: true });
      expect(readSeal(folder, key)).not.toBe('altered');

      const [body = '', signature = ''] = readFileSync(file('sceau'), 'utf8').split('.');
      const later = Buffer.from(body, 'base64url').toString('utf8').replace('2027-01', '2029-01');
      writeFileSync(file('sceau'), `${Buffer.from(later).toString('base64url')}.${signature}`);
      expect(readSeal(folder, key)).toBe('altered');
      cpSync(intact, folder, { recursive: true });
      expect(readSeal(folder, '')).toBe('altered');
      rmSync(file('sceau'));
      expect(readSeal(folder, key)).toBe('altered');
    } finally {
      rmSync(intact, { recursive: true, force: true });
    }
  });

  it('asks nothing of the sources', () => {
    expect(packageSeal()).toBeNull();
  });
});
