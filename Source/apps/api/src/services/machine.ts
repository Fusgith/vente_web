import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { join } from 'node:path';

/**
 * This PC's identifier, kept until Windows is reinstalled (ADR-0013); null when it cannot be
 * read: the unlimited version then runs rather than lock a shop that paid for it.
 */
export function machineId(): string | null {
  if (process.platform !== 'win32') return null;
  try {
    const output = execFileSync(
      join(process.env.SystemRoot ?? 'C:\\Windows', 'System32', 'reg.exe'),
      ['query', 'HKLM\\SOFTWARE\\Microsoft\\Cryptography', '/v', 'MachineGuid'],
      { encoding: 'utf8', windowsHide: true },
    );
    const guid = /MachineGuid\s+REG_SZ\s+(\S+)/.exec(output)?.[1];
    return guid ? createHash('sha256').update(`vente-web:${guid}`).digest('base64url') : null;
  } catch {
    return null;
  }
}
