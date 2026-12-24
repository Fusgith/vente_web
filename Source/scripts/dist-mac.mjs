// Builds the Mac version of a shop folder already built for Windows (ADR-0015, T-110). From Source/:
//   node scripts/dist-mac.mjs --dossier <nom simplifié du magasin>
// The distribution tool (scripts/outil.mjs) runs it after dist.mjs when « Aussi la version Mac »
// is ticked. The Windows folder's API (sealed, ADR-0013), PWA, guide and names are reused as they
// are; Node, PostgreSQL, Caddy and the password module come in their Mac (Apple chip) builds.
// Out: Dist/<dossier>-mac-<date-heure>.zip, with « <nom>.app » and its LISEZ-MOI.txt. On the Mac the shop is
// served by that Mac alone, on its network (Caddyfile-local): no domain, no service, no VPN.
import { createHash } from 'node:crypto';
import {
  createWriteStream,
  existsSync,
  mkdirSync,
  readFileSync,
  readdirSync,
  renameSync,
  rmSync,
  writeFileSync,
} from 'node:fs';
import { dirname, join, relative, resolve, sep } from 'node:path';
import { Readable } from 'node:stream';
import { pipeline } from 'node:stream/promises';
import { fileURLToPath } from 'node:url';
import { parseArgs } from 'node:util';

import { openZip, readTarGz, ZipWriter } from './archives.mjs';
import { buildStamp } from './installateur.mjs';

const source = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const distRoot = resolve(source, '..', 'Dist');
const cache = join(distRoot, '.telechargements');
const mac = join(source, 'infra', 'mac');
const usage = 'Usage : node scripts/dist-mac.mjs --dossier <dossier de Dist déjà construit>';

// Mac builds, pinned like the Windows ones (journal, T-110). EnterpriseDB publishes no hash for
// its Mac archive: the first download's is recorded beside it and checked ever after (H86).
const DOWNLOADS = {
  node: {
    file: 'node-v24.15.0-darwin-arm64.tar.gz',
    url: 'https://nodejs.org/dist/v24.15.0/node-v24.15.0-darwin-arm64.tar.gz',
    sha256: '372331b969779ab5d15b949884fc6eaf88d5afe87bde8ba881d6400b9100ffc4',
  },
  // The official build: the Mac serves its network only, it needs no OVH DNS module.
  caddy: {
    file: 'caddy_2.11.7_mac_arm64.tar.gz',
    url: 'https://github.com/caddyserver/caddy/releases/download/v2.11.7/caddy_2.11.7_mac_arm64.tar.gz',
    sha256: 'cda3030e5d5b13eb9f0b6fb541037f633bddd958c070c5f561d7a5cccb581665',
  },
  postgresql: {
    file: 'postgresql-16.16-osx-binaries.zip',
    url: 'https://sbp.enterprisedb.com/getfile.jsp?fileid=1260804',
  },
  // The password module's Mac part (@node-rs/argon2 loads it by the platform's name), checked by
  // the npm registry's own integrity value.
  argon2: {
    file: 'argon2-darwin-arm64-2.2.1.tgz',
    url: 'https://registry.npmjs.org/@node-rs/argon2-darwin-arm64/-/argon2-darwin-arm64-2.2.1.tgz',
    sha512:
      'aJWtws4QUJX47NPnOr7j8KnxUtBESV3qPXijqw/vV7cZdMbcI4sKeHmH23ER2vpgALzXLhO53Lno3wkP7Xgl6g==',
  },
};

// What the Windows folder carries for Windows only (programs, services, VPN, OVH, its scripts).
const WINDOWS_ONLY = [
  /\.(exe|dll|msi|ps1)$/i,
  /^installation\.env$/,
  /^scripts\/dns-local\.mjs$/,
  /^caddy\/(Caddyfile|Caddyfile-distant|tls-ovh\.caddy)$/,
  /^api\/node_modules\/@node-rs\/argon2-win32-x64-msvc\//,
  /\/node_modules\/\.bin\//,
];

function stop(lines) {
  for (const line of lines) console.error(line);
  process.exit(1);
}

const hash = (algorithm, path, encoding) =>
  createHash(algorithm).update(readFileSync(path)).digest(encoding);

/** Whether the EnterpriseDB download is the PostgreSQL archive, not an error page. */
function looksLikePostgres(path) {
  try {
    const zip = openZip(path);
    zip.close();
    return zip.entries.some((entry) => entry.name === 'pgsql/bin/pg_ctl');
  } catch {
    return false;
  }
}

/** The cached download, fetched once, always checked against its pinned (or recorded) hash. */
async function fetchPinned(download) {
  const path = join(cache, download.file);
  if (!existsSync(path)) {
    console.log(`Téléchargement de ${download.file}…`);
    mkdirSync(cache, { recursive: true });
    const response = await fetch(download.url);
    if (!response.ok || !response.body)
      stop([`Téléchargement impossible : ${download.url} (${response.status})`]);
    await pipeline(Readable.fromWeb(response.body), createWriteStream(`${path}.part`));
    renameSync(`${path}.part`, path);
  }
  let expected = download.sha256 ?? download.sha512;
  const algorithm = download.sha512 === undefined ? 'sha256' : 'sha512';
  const actual = hash(algorithm, path, algorithm === 'sha256' ? 'hex' : 'base64');
  if (expected === undefined) {
    const recorded = `${path}.sha256`;
    if (!existsSync(recorded)) {
      if (!looksLikePostgres(path))
        stop([`${download.file} n’est pas l’archive de PostgreSQL : supprimez-le puis relancez.`]);
      writeFileSync(recorded, `${actual}\n`);
      console.log(`Empreinte de ${download.file} enregistrée : ${actual}`);
    }
    expected = readFileSync(recorded, 'utf8').trim();
  }
  if (actual !== expected) {
    stop([
      `Empreinte inattendue pour ${download.file} : ${actual}`,
      'Supprimez-le de ce dossier puis relancez ; ne changez l’empreinte qu’après vérification.',
    ]);
  }
  return path;
}

/** An .icns holding the 512 px PNG (ic09): Finder scales it for the other sizes. */
function icns(png) {
  const header = Buffer.alloc(8);
  header.write('icns', 0, 'latin1');
  header.writeUInt32BE(16 + png.length, 4);
  const chunk = Buffer.alloc(8);
  chunk.write('ic09', 0, 'latin1');
  chunk.writeUInt32BE(8 + png.length, 4);
  return Buffer.concat([header, chunk, png]);
}

const xml = (text) => text.replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;');

/** A text file of the Mac kit, with Unix line ends whatever the checkout did. */
const kitText = (file) => readFileSync(join(mac, file), 'utf8').replace(/\r\n/g, '\n');

let options;
try {
  options = parseArgs({ options: { dossier: { type: 'string' } }, strict: true }).values;
} catch (error) {
  stop([error.message, usage]);
}
if (!options.dossier) stop([usage]);
// The Windows folder pnpm dist leaves before packing its installer (T-113).
const construction = join(distRoot, '.construction');
const target = resolve(construction, options.dossier);
if (!target.startsWith(construction + sep)) stop([`Dossier inattendu : ${options.dossier}`]);
const windowsApp = join(target, 'app');
if (!existsSync(join(windowsApp, 'api', 'dist', 'index.js')))
  stop([`Construisez d’abord la version Windows de ce magasin : ${windowsApp} manque.`]);

const { name } = JSON.parse(readFileSync(join(windowsApp, 'nom.json'), 'utf8'));
const fullVersion = readFileSync(join(windowsApp, 'version.txt'), 'utf8').trim();
const version = /^\d+(\.\d+)*/.exec(fullVersion)?.[0] ?? '1.0';
const appName = `${name.replaceAll('/', '-').replaceAll(':', '-')}.app`;
const slug = relative(construction, target);

const files = {};
for (const [key, download] of Object.entries(DOWNLOADS)) files[key] = await fetchPinned(download);

console.log(`Construction de la version Mac de « ${name} »…`);
// The Windows build's own date and time: both files of one build end alike (T-124).
const built = / du (\d{2})\/(\d{2})\/(\d{4}) (\d{2}):(\d{2})/.exec(fullVersion);
const stamp = built
  ? `${built[3]}-${built[2]}-${built[1]}-${built[4]}h${built[5]}`
  : buildStamp(new Date()).replace(' ', '-');
const output = join(distRoot, `${slug}-mac-${stamp}.zip`);
rmSync(output, { force: true });
const zip = new ZipWriter(`${output}.part`);
const contents = `${appName}/Contents`;
const res = `${contents}/Resources`;

// The bundle: its description, its launcher, the window's scripts, the name and the icon.
zip.addFile(
  `${contents}/Info.plist`,
  Buffer.from(
    kitText('Info.plist')
      .replaceAll('__NOM__', xml(name))
      .replaceAll('__ID__', slug.replace(/[^A-Za-z0-9.-]/g, '-'))
      .replaceAll('__VERSION__', version),
  ),
);
zip.addFile(`${contents}/MacOS/gestion`, Buffer.from(kitText('lanceur.sh')), 0o755);
for (const script of readdirSync(join(mac, 'outils'))) {
  zip.addFile(`${res}/outils/${script}`, Buffer.from(kitText(join('outils', script))), 0o755);
}
zip.addFile(`${res}/nom.txt`, Buffer.from(`${name}\n`));
const icon = join(windowsApp, 'web', 'icons', 'icon-512.png');
if (existsSync(icon)) zip.addFile(`${res}/AppIcon.icns`, icns(readFileSync(icon)));

// The Windows folder's own files, less what only serves on Windows.
const appRoot = `${res}/app`;
let copied = 0;
for (const entry of readdirSync(windowsApp, { recursive: true, withFileTypes: true })) {
  if (!entry.isFile()) continue;
  const path = join(entry.parentPath, entry.name);
  const file = relative(windowsApp, path).split(sep).join('/');
  if (/^(node|pgsql)\//.test(file) || WINDOWS_ONLY.some((pattern) => pattern.test(file))) continue;
  zip.addFile(`${appRoot}/${file}`, readFileSync(path));
  copied += 1;
}

// Node: only its program.
const node = readTarGz(readFileSync(files.node)).find(
  (entry) => entry.name === 'node-v24.15.0-darwin-arm64/bin/node',
);
if (!node) stop([`node introuvable dans ${DOWNLOADS.node.file}`]);
zip.addFile(`${appRoot}/node/node`, node.data, 0o755);

const caddy = readTarGz(readFileSync(files.caddy)).find((entry) => entry.name === 'caddy');
if (!caddy) stop([`caddy introuvable dans ${DOWNLOADS.caddy.file}`]);
zip.addFile(`${appRoot}/caddy/caddy`, caddy.data, 0o755);

const argon2 = `${appRoot}/api/node_modules/@node-rs/argon2-darwin-arm64`;
let argon2Files = 0;
for (const entry of readTarGz(readFileSync(files.argon2))) {
  if (entry.type !== 'file' || !entry.name.startsWith('package/')) continue;
  zip.addFile(`${argon2}/${entry.name.slice('package/'.length)}`, entry.data);
  argon2Files += 1;
}
if (argon2Files === 0) stop([`Module de mot de passe vide : ${DOWNLOADS.argon2.file}`]);

// PostgreSQL: its programs, libraries and shared files, not pgAdmin, StackBuilder or docs; the
// libraries' links and the programs' modes are kept, the bytes copied as they are compressed.
const postgres = openZip(files.postgresql);
let pgFiles = 0;
for (const entry of postgres.entries) {
  if (!/^pgsql\/(bin|lib|share)\//.test(entry.name)) continue;
  const mode = entry.mode || (entry.name.startsWith('pgsql/bin/') ? 0o100755 : 0o100644);
  zip.addRaw(`${appRoot}/${entry.name}`, entry, postgres.raw(entry), mode);
  pgFiles += 1;
}
postgres.close();
if (pgFiles === 0) stop([`Aucun programme PostgreSQL dans ${DOWNLOADS.postgresql.file}`]);

zip.addFile(
  'LISEZ-MOI.txt',
  Buffer.from(
    kitText('LISEZ-MOI.txt')
      .replaceAll('__NOM__', name)
      .replaceAll('__APP__', appName)
      .replaceAll('__VERSION__', fullVersion),
  ),
);
zip.close();
renameSync(`${output}.part`, output);
console.log(`${copied} fichiers repris de la version Windows, ${pgFiles} de PostgreSQL.`);
console.log(`Prêt : ${relative(resolve(source, '..'), output)} (version ${fullVersion})`);
