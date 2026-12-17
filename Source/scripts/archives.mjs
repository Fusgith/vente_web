// Archives of the Mac package (ADR-0015) in plain Node, no new dependency: Windows' disk cannot
// keep a Mac program's execute bit nor a library's symbolic link, so nothing is unpacked; the
// entries go straight from the downloads into the package's zip, with their Unix modes.
import { closeSync, fstatSync, openSync, readSync, writeSync } from 'node:fs';
import { crc32, deflateRawSync, gunzipSync } from 'node:zlib';

const S_IFDIR = 0o040000;
const S_IFREG = 0o100000;
const S_IFLNK = 0o120000;

/** A NUL-terminated text field of a tar header. */
function text(header, start, length) {
  const raw = header.subarray(start, start + length);
  const end = raw.indexOf(0);
  return raw.subarray(0, end === -1 ? length : end).toString('utf8');
}

/** The key=value records of a pax extended header ("<length> key=value\n"). */
function paxRecords(data) {
  const records = {};
  let offset = 0;
  while (offset < data.length) {
    const space = data.indexOf(0x20, offset);
    if (space === -1) break;
    const length = Number(data.toString('latin1', offset, space));
    if (!length) break;
    const record = data.toString('utf8', space + 1, offset + length - 1);
    const equal = record.indexOf('=');
    records[record.slice(0, equal)] = record.slice(equal + 1);
    offset += length;
  }
  return records;
}

/**
 * The entries of a .tar.gz: { name, type: 'file' | 'dir' | 'link', mode, data?, target? }.
 * Long names come from pax or GNU headers (npm and Node tarballs use both).
 */
export function readTarGz(buffer) {
  const tar = gunzipSync(buffer);
  const entries = [];
  let pax = {};
  let gnuName;
  let offset = 0;
  while (offset + 512 <= tar.length) {
    const header = tar.subarray(offset, offset + 512);
    if (header.every((byte) => byte === 0)) break;
    const size = parseInt(text(header, 124, 12).trim() || '0', 8);
    const type = header[156] === 0 ? '0' : String.fromCharCode(header[156]);
    const data = tar.subarray(offset + 512, offset + 512 + size);
    offset += 512 + Math.ceil(size / 512) * 512;
    if (type === 'x') {
      pax = paxRecords(data);
      continue;
    }
    if (type === 'L') {
      gnuName = text(data, 0, data.length);
      continue;
    }
    if (type === 'g' || type === 'K') continue;
    const ustar = header.toString('latin1', 257, 263) === 'ustar\0';
    const prefix = ustar ? text(header, 345, 155) : '';
    const name =
      pax.path ?? gnuName ?? (prefix ? `${prefix}/${text(header, 0, 100)}` : text(header, 0, 100));
    const mode = parseInt(text(header, 100, 8).trim() || '0', 8) & 0o7777;
    if (type === '5') entries.push({ name, type: 'dir', mode });
    else if (type === '2')
      entries.push({ name, type: 'link', mode, target: pax.linkpath ?? text(header, 157, 100) });
    else if (type === '0' || type === '7') entries.push({ name, type: 'file', mode, data });
    pax = {};
    gnuName = undefined;
  }
  return entries;
}

/**
 * A zip read from disk by offsets (the PostgreSQL archive is several hundred MB): its entries,
 * each with its Unix mode when the zip was made on a Mac, and its bytes exactly as stored.
 */
export function openZip(path) {
  const fd = openSync(path, 'r');
  const size = fstatSync(fd).size;
  const read = (position, length) => {
    const buffer = Buffer.alloc(length);
    readSync(fd, buffer, 0, length, position);
    return buffer;
  };
  const tailLength = Math.min(size, 65_557);
  const tail = read(size - tailLength, tailLength);
  const eocd = tail.lastIndexOf(Buffer.from([0x50, 0x4b, 0x05, 0x06]));
  if (eocd === -1) throw new Error(`Archive zip illisible : ${path}`);
  let count = tail.readUInt16LE(eocd + 10);
  let directorySize = tail.readUInt32LE(eocd + 12);
  let directoryOffset = tail.readUInt32LE(eocd + 16);
  if (count === 0xffff || directoryOffset === 0xffffffff) {
    const locator = eocd - 20;
    if (locator < 0 || tail.readUInt32LE(locator) !== 0x07064b50)
      throw new Error(`Archive zip64 illisible : ${path}`);
    const zip64 = read(Number(tail.readBigUInt64LE(locator + 8)), 56);
    count = Number(zip64.readBigUInt64LE(32));
    directorySize = Number(zip64.readBigUInt64LE(40));
    directoryOffset = Number(zip64.readBigUInt64LE(48));
  }
  const directory = read(directoryOffset, directorySize);
  const entries = [];
  let at = 0;
  for (let index = 0; index < count; index += 1) {
    if (directory.readUInt32LE(at) !== 0x02014b50)
      throw new Error(`Répertoire zip abîmé : ${path}`);
    const unix = directory.readUInt16LE(at + 4) >> 8 === 3;
    const flags = directory.readUInt16LE(at + 8);
    const nameLength = directory.readUInt16LE(at + 28);
    const extraLength = directory.readUInt16LE(at + 30);
    const entry = {
      name: directory.toString(flags & 0x800 ? 'utf8' : 'latin1', at + 46, at + 46 + nameLength),
      method: directory.readUInt16LE(at + 10),
      crc: directory.readUInt32LE(at + 16),
      compressed: directory.readUInt32LE(at + 20),
      size: directory.readUInt32LE(at + 24),
      mode: unix ? directory.readUInt32LE(at + 38) >>> 16 : 0,
      local: directory.readUInt32LE(at + 42),
    };
    // Sizes and offset past 4 GB live in the zip64 extra field, in this order.
    for (let extra = at + 46 + nameLength; extra + 4 <= at + 46 + nameLength + extraLength;) {
      const id = directory.readUInt16LE(extra);
      let field = extra + 4;
      if (id === 1) {
        for (const key of ['size', 'compressed', 'local']) {
          if (entry[key] !== 0xffffffff) continue;
          entry[key] = Number(directory.readBigUInt64LE(field));
          field += 8;
        }
      }
      extra += 4 + directory.readUInt16LE(extra + 2);
    }
    entries.push(entry);
    at += 46 + nameLength + extraLength + directory.readUInt16LE(at + 32);
  }
  return {
    entries,
    /** The entry's bytes as stored in the zip, still compressed. */
    raw(entry) {
      const local = read(entry.local, 30);
      const start = entry.local + 30 + local.readUInt16LE(26) + local.readUInt16LE(28);
      return read(start, entry.compressed);
    },
    close: () => closeSync(fd),
  };
}

/** MS-DOS date and time of the zip headers. */
function dosStamp(date) {
  return {
    time: (date.getHours() << 11) | (date.getMinutes() << 5) | Math.floor(date.getSeconds() / 2),
    date: ((date.getFullYear() - 1980) << 9) | ((date.getMonth() + 1) << 5) | date.getDate(),
  };
}

/**
 * A zip written as it goes, made "on Unix" so that macOS's Archive Utility restores the modes
 * and the links. Parent folders are added by themselves; zip64 past 65 535 entries.
 */
export class ZipWriter {
  #fd;
  #offset = 0;
  #central = [];
  #folders = new Set();
  #stamp = dosStamp(new Date());

  constructor(path) {
    this.#fd = openSync(path, 'w');
  }

  #write(buffer) {
    writeSync(this.#fd, buffer);
    this.#offset += buffer.length;
  }

  #parents(name) {
    const parts = name.split('/').slice(0, -1);
    for (let depth = 1; depth <= parts.length; depth += 1) {
      const folder = `${parts.slice(0, depth).join('/')}/`;
      if (this.#folders.has(folder)) continue;
      this.#folders.add(folder);
      this.#record(folder, 0, 0, Buffer.alloc(0), 0, S_IFDIR | 0o755);
    }
  }

  #record(name, method, crc, stored, size, mode) {
    if (this.#offset > 0xfffffffe || stored.length > 0xfffffffe)
      throw new Error('Paquet Mac de plus de 4 Go : non prévu.');
    const fileName = Buffer.from(name, 'utf8');
    const local = Buffer.alloc(30);
    local.writeUInt32LE(0x04034b50, 0);
    local.writeUInt16LE(20, 4);
    local.writeUInt16LE(0x800, 6); // names in UTF-8
    local.writeUInt16LE(method, 8);
    local.writeUInt16LE(this.#stamp.time, 10);
    local.writeUInt16LE(this.#stamp.date, 12);
    local.writeUInt32LE(crc, 14);
    local.writeUInt32LE(stored.length, 18);
    local.writeUInt32LE(size, 22);
    local.writeUInt16LE(fileName.length, 26);
    const central = Buffer.alloc(46);
    central.writeUInt32LE(0x02014b50, 0);
    central.writeUInt16LE((3 << 8) | 20, 4); // made by Unix: the mode below is read
    local.copy(central, 6, 4, 30);
    central.writeUInt32LE(((mode << 16) | (mode & S_IFDIR ? 0x10 : 0)) >>> 0, 38);
    central.writeUInt32LE(this.#offset, 42);
    this.#central.push(Buffer.concat([central, fileName]));
    this.#write(local);
    this.#write(fileName);
    this.#write(stored);
  }

  /** A file with its Unix permissions (0o755 for a program). */
  addFile(name, data, permissions = 0o644) {
    this.#parents(name);
    this.#record(name, 8, crc32(data), deflateRawSync(data), data.length, S_IFREG | permissions);
  }

  /** A symbolic link: its target is its content. */
  addLink(name, target) {
    this.#parents(name);
    const data = Buffer.from(target, 'utf8');
    this.#record(name, 0, crc32(data), data, data.length, S_IFLNK | 0o755);
  }

  /** An entry copied as stored from another zip, with its mode or the one given. */
  addRaw(name, entry, stored, mode) {
    if (name.endsWith('/')) {
      this.#parents(`${name}x`);
      return;
    }
    this.#parents(name);
    this.#record(name, entry.method, entry.crc, stored, entry.size, mode);
  }

  close() {
    const start = this.#offset;
    for (const record of this.#central) this.#write(record);
    const size = this.#offset - start;
    const count = this.#central.length;
    if (this.#offset > 0xfffffffe) throw new Error('Paquet Mac de plus de 4 Go : non prévu.');
    if (count > 0xfffe) {
      const zip64 = Buffer.alloc(56);
      zip64.writeUInt32LE(0x06064b50, 0);
      zip64.writeBigUInt64LE(44n, 4);
      zip64.writeUInt16LE((3 << 8) | 45, 12);
      zip64.writeUInt16LE(45, 14);
      zip64.writeBigUInt64LE(BigInt(count), 24);
      zip64.writeBigUInt64LE(BigInt(count), 32);
      zip64.writeBigUInt64LE(BigInt(size), 40);
      zip64.writeBigUInt64LE(BigInt(start), 48);
      const locator = Buffer.alloc(20);
      locator.writeUInt32LE(0x07064b50, 0);
      locator.writeBigUInt64LE(BigInt(this.#offset), 8);
      locator.writeUInt32LE(1, 16);
      this.#write(zip64);
      this.#write(locator);
    }
    const end = Buffer.alloc(22);
    end.writeUInt32LE(0x06054b50, 0);
    end.writeUInt16LE(Math.min(count, 0xffff), 8);
    end.writeUInt16LE(Math.min(count, 0xffff), 10);
    end.writeUInt32LE(size, 12);
    end.writeUInt32LE(start, 16);
    this.#write(end);
    closeSync(this.#fd);
  }
}
