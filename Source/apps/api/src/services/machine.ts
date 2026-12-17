import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { join } from 'node:path';

/** Where each system keeps an identifier that survives a restart but not a reinstall. */
function rawId(): string | undefined {
  if (process.platform === 'win32') {
    const output = execFileSync(
      join(process.env.SystemRoot ?? 'C:\\Windows', 'System32', 'reg.exe'),
      ['query', 'HKLM\\SOFTWARE\\Microsoft\\Cryptography', '/v', 'MachineGuid'],
      { encoding: 'utf8', windowsHide: true },
    );
    return /MachineGuid\s+REG_SZ\s+(\S+)/.exec(output)?.[1];
  }
  if (process.platform === 'darwin') {
    // The Mac's hardware UUID (ADR-0015), the one « Informations système » shows.
    const output = execFileSync('/usr/sbin/ioreg', ['-rd1', '-c', 'IOPlatformExpertDevice'], {
      encoding: 'utf8',
    });
    return /"IOPlatformUUID"\s*=\s*"([^"]+)"/.exec(output)?.[1];
  }
  return undefined;
}

/**
 * This PC's (or Mac's) identifier, kept until the system is reinstalled (ADR-0013); null when it
 * cannot be read: the unlimited version then runs rather than lock a shop that paid for it.
 */
export function machineId(): string | null {
  try {
    const id = rawId();
    return id ? createHash('sha256').update(`vente-web:${id}`).digest('base64url') : null;
  } catch {
    return null;
  }
}
