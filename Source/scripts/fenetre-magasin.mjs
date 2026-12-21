// Builds the shop's window (tools/magasin, T-104, ADR-0011): one .exe, compiled by the C#
// compiler every Windows ships (.NET Framework 4.8), so there is nothing to install to build or
// to run it. The frame, the cards and the command runner are shared with tools/atelier.
// Called by scripts/dist.mjs. Alone, to look at its pages without administrator rights:
//   node scripts/fenetre-magasin.mjs <file.exe> --essai
import { spawnSync } from 'node:child_process';
import {
  existsSync,
  mkdirSync,
  mkdtempSync,
  readFileSync,
  readdirSync,
  rmSync,
  writeFileSync,
} from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const tools = resolve(dirname(fileURLToPath(import.meta.url)), '..', 'tools');
const SHARED = [
  'Avancement.cs',
  'Cadre.cs',
  'Carte.cs',
  'Choix.cs',
  'Execution.cs',
  'FenetreActions.cs',
  'Logo.cs',
  'Theme.cs',
].map((file) => join(tools, 'atelier', file));

// System.Drawing of the .NET Framework draws the icon: Windows PowerShell, not PowerShell 7.
const DRAW_ICON = [
  "$ErrorActionPreference = 'Stop'",
  'Add-Type -TypeDefinition (Get-Content -Raw -Encoding UTF8 $env:VW_LOGO) -ReferencedAssemblies System.Drawing',
  '[IO.File]::WriteAllBytes($env:VW_ICON, [VenteWebAtelier.Logo]::Ico())',
].join('; ');

function checked(program, args, env) {
  const result = spawnSync(program, args, { encoding: 'utf8', env: { ...process.env, ...env } });
  if (result.status !== 0) {
    throw new Error(
      [result.error?.message, result.stdout, result.stderr].filter(Boolean).join('\n'),
    );
  }
}

/**
 * Compiles a Windows program of the shop with the C# compiler every Windows ships: the app icon,
 * the shop's manifest (administrator unless `elevated: false`), the given sources and assemblies.
 */
export function compileProgram(exe, { sources, references = [], elevated = true }) {
  const system = process.env.SystemRoot ?? 'C:\\Windows';
  const csc = join(system, 'Microsoft.NET', 'Framework64', 'v4.0.30319', 'csc.exe');
  if (!existsSync(csc)) throw new Error(`Compilateur C# de Windows introuvable : ${csc}`);
  const work = mkdtempSync(join(tmpdir(), 'vente-web-fenetre-'));
  try {
    const icon = join(work, 'icone.ico');
    checked(
      join(system, 'System32', 'WindowsPowerShell', 'v1.0', 'powershell.exe'),
      ['-NoProfile', '-NonInteractive', '-Command', DRAW_ICON],
      { VW_LOGO: join(tools, 'atelier', 'Logo.cs'), VW_ICON: icon },
    );
    const manifest = join(work, 'fenetre.manifest');
    const text = readFileSync(join(tools, 'magasin', 'gestion-magasin.manifest'), 'utf8');
    writeFileSync(manifest, elevated ? text : text.replace('requireAdministrator', 'asInvoker'));
    mkdirSync(dirname(exe), { recursive: true });
    checked(csc, [
      '/nologo',
      '/target:winexe',
      '/codepage:65001',
      '/utf8output',
      '/optimize+',
      `/win32icon:${icon}`,
      `/win32manifest:${manifest}`,
      '/r:System.Windows.Forms.dll',
      '/r:System.Drawing.dll',
      ...references.map((name) => `/r:${name}`),
      `/out:${exe}`,
      ...sources,
    ]);
  } finally {
    rmSync(work, { recursive: true, force: true });
  }
}

/** Compiles the window into `exe`; `elevated: false` only to look at its pages. */
export function buildShopWindow(exe, { elevated = true } = {}) {
  const own = join(tools, 'magasin');
  compileProgram(exe, {
    elevated,
    references: ['System.ServiceProcess.dll'],
    sources: [
      ...SHARED,
      ...readdirSync(own)
        .filter((file) => file.endsWith('.cs'))
        .map((file) => join(own, file)),
    ],
  });
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const exe = process.argv[2];
  if (!exe) {
    console.error('Usage : node scripts/fenetre-magasin.mjs <fichier.exe> [--essai]');
    process.exit(1);
  }
  buildShopWindow(resolve(exe), { elevated: !process.argv.includes('--essai') });
  console.log(`Fenêtre construite : ${resolve(exe)}`);
}
