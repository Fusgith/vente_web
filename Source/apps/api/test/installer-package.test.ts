import { mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { inflateRawSync } from 'node:zlib';

import { afterEach, beforeEach, describe, expect, it } from 'vitest';

// @ts-expect-error -- build scripts in plain JavaScript
import { openZip } from '../../../scripts/archives.mjs';
// @ts-expect-error -- build scripts in plain JavaScript
import * as installateur from '../../../scripts/installateur.mjs';

interface Entry {
  name: string;
  method: number;
}

const { SIGNATURE, buildStamp, installerBaseName, latestBuild, packInstaller } = installateur;

describe('the one-file installer (T-113, ADR-0017)', () => {
  let work: string;
  beforeEach(() => {
    work = mkdtempSync(join(tmpdir(), 'installateur-'));
  });
  afterEach(() => rmSync(work, { recursive: true, force: true }));

  it('is named after the shop, without what Windows forbids in a file name', () => {
    expect(installerBaseName('Épicerie Rasoa & Fils')).toBe('Épicerie Rasoa & Fils - Installation');
    expect(installerBaseName('A/B: "C"?')).toBe('A B C - Installation');
    expect(installerBaseName(' ... ')).toBe('Vente Web - Installation');
  });

  it('ends with the date and time of its build, and the newest one is found (T-124)', () => {
    expect(buildStamp(new Date(2026, 0, 5, 8, 9))).toBe('2026-01-05 08h09');
    expect(latestBuild(work, 'Rasoa - Installation', '.exe')).toBeNull();
    const add = (file: string) => writeFileSync(join(work, file), '');
    add('Rasoa - Installation.exe');
    expect(latestBuild(work, 'Rasoa - Installation', '.exe')).toBe('Rasoa - Installation.exe');
    add('Rasoa - Installation 2026-12-24 17h05.exe');
    add('Rasoa - Installation 2026-12-24 08h39.exe');
    add('Rasoa - Installation 2026-12-25 07h00.exe.part');
    add('Rasoa - Installation copie.exe');
    add('rasoa-mac-2026-12-24-08h39.zip');
    expect(latestBuild(work, 'Rasoa - Installation', '.exe')).toBe(
      'Rasoa - Installation 2026-12-24 17h05.exe',
    );
    expect(latestBuild(work, 'rasoa-mac', '.zip')).toBe('rasoa-mac-2026-12-24-08h39.zip');
  });

  it('puts the program, then the folder under its root, then where the zip starts', () => {
    const folder = join(work, 'construit');
    mkdirSync(join(folder, 'app', 'api'), { recursive: true });
    writeFileSync(join(folder, 'app', 'version.txt'), '1.0\n');
    writeFileSync(join(folder, 'app', 'api', 'index.js'), 'console.log(1);\n');
    const stub = join(work, 'programme.exe');
    writeFileSync(stub, 'MZ programme');
    const exe = join(work, 'Rasoa - Installation.exe');

    packInstaller(stub, folder, 'rasoa', exe);

    const bytes = readFileSync(exe);
    expect(bytes.subarray(0, 12).toString()).toBe('MZ programme');
    expect(bytes.subarray(-8).toString('ascii')).toBe(SIGNATURE);
    const start = Number(bytes.readBigUInt64LE(bytes.length - 16));
    expect(start).toBe(12);
    const zipFile = join(work, 'charge.zip');
    writeFileSync(zipFile, bytes.subarray(start, bytes.length - 16));
    const zip = openZip(zipFile);
    try {
      const files = (zip.entries as Entry[]).filter((entry) => !entry.name.endsWith('/'));
      expect(files.map((entry) => entry.name).sort()).toEqual([
        'rasoa/app/api/index.js',
        'rasoa/app/version.txt',
      ]);
      const version = files.find((entry) => entry.name.endsWith('version.txt'));
      const raw = zip.raw(version) as Buffer;
      expect((version?.method === 8 ? inflateRawSync(raw) : raw).toString()).toBe('1.0\n');
    } finally {
      zip.close();
    }
  });
});
