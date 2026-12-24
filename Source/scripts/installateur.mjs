// The shop's installer in one file (T-113, ADR-0017): the program of tools/installateur, then the
// built folder zipped, then 16 bytes: where the zip starts (8 bytes, little-endian) and VWINST01.
// The program reads its own end, shows the folder and the Desktop shortcut it proposes, writes the
// files, then opens « Gestion du magasin » on its Install page. Called by scripts/dist.mjs.
import {
  closeSync,
  copyFileSync,
  openSync,
  readFileSync,
  readSync,
  readdirSync,
  renameSync,
  rmSync,
  statSync,
  writeSync,
} from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { ZipWriter } from './archives.mjs';
import { compileProgram } from './fenetre-magasin.mjs';

const tools = resolve(dirname(fileURLToPath(import.meta.url)), '..', 'tools');
export const SIGNATURE = 'VWINST01';

/** « 2026-12-24 08h39 » (local time): ends the name of each built file, oldest first when sorted. */
export function buildStamp(date) {
  const two = (value) => String(value).padStart(2, '0');
  const day = `${date.getFullYear()}-${two(date.getMonth() + 1)}-${two(date.getDate())}`;
  return `${day} ${two(date.getHours())}h${two(date.getMinutes())}`;
}

/** The newest file of `folder` named `base`, with or without a build stamp (T-124), or null. */
export function latestBuild(folder, base, extension) {
  const stamp = /^[ -]\d{4}-\d{2}-\d{2}[ -]\d{2}h\d{2}$/;
  const found = readdirSync(folder)
    .filter((file) => file.startsWith(base) && file.endsWith(extension))
    .map((file) => ({ file, end: file.slice(base.length, -extension.length) }))
    .filter(({ end }) => end === '' || stamp.test(end))
    .sort((a, b) => (a.end < b.end ? -1 : 1));
  return found.at(-1)?.file ?? null;
}

/** « Épicerie Rasoa - Installation »: what the seller sends, without what Windows forbids. */
export function installerBaseName(name) {
  const clean = name
    .replace(/[<>:"/\\|?*]/g, ' ')
    .replace(/\p{Cc}/gu, ' ')
    .replace(/\s+/g, ' ')
    .trim()
    .replace(/[. ]+$/, '');
  return `${clean || 'Vente Web'} - Installation`;
}

function addFolder(zip, folder, prefix) {
  for (const entry of readdirSync(folder, { withFileTypes: true })) {
    const path = join(folder, entry.name);
    const name = `${prefix}/${entry.name}`;
    if (entry.isDirectory()) addFolder(zip, path, name);
    else if (entry.isFile()) zip.addFile(name, readFileSync(path));
  }
}

/** Appends `folder` (under the root `root`) to the program `stub`, into `exe`. */
export function packInstaller(stub, folder, root, exe) {
  const part = `${exe}.part`;
  const zipFile = `${exe}.zip.part`;
  try {
    const zip = new ZipWriter(zipFile);
    addFolder(zip, folder, root);
    zip.close();
    copyFileSync(stub, part);
    const start = statSync(part).size;
    const out = openSync(part, 'a');
    const input = openSync(zipFile, 'r');
    try {
      const buffer = Buffer.alloc(1 << 20);
      let read;
      while ((read = readSync(input, buffer, 0, buffer.length, null)) > 0)
        writeSync(out, buffer, 0, read);
      const trailer = Buffer.alloc(16);
      trailer.writeBigUInt64LE(BigInt(start), 0);
      trailer.write(SIGNATURE, 8, 'ascii');
      writeSync(out, trailer);
    } finally {
      closeSync(input);
      closeSync(out);
    }
    renameSync(part, exe);
  } finally {
    rmSync(zipFile, { force: true });
    rmSync(part, { force: true });
  }
}

/** Compiles the installer program; `elevated: false` only for the automatic tests. */
export function buildInstallerProgram(exe, { elevated = true } = {}) {
  compileProgram(exe, {
    elevated,
    references: [
      'System.IO.Compression.dll',
      'System.ServiceProcess.dll',
      'System.Web.Extensions.dll',
    ],
    sources: [
      join(tools, 'atelier', 'Logo.cs'),
      join(tools, 'atelier', 'Theme.cs'),
      join(tools, 'installateur', 'Charge.cs'),
      join(tools, 'installateur', 'Installateur.cs'),
    ],
  });
}
