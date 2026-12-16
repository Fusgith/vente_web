import { readdirSync, readFileSync } from 'node:fs';
import { join } from 'node:path';

import { describe, expect, it } from 'vitest';

import { guideHtml } from '../../guide/plugin.js';
import { ROLE_CHAPTER } from './chapters.js';

const html = guideHtml();
const plain = (text: string) => text.replace(/\s+/g, ' ').trim();

describe('user guide (T-107)', () => {
  it('is one file: no address, no script, every picture inside', () => {
    expect(html).not.toMatch(/https?:|<script|\.webp"/);
    expect(html.match(/src="data:image\/webp;base64,/g)?.length).toBeGreaterThan(30);
  });

  it('has the chapter each role opens, and no dead link', () => {
    const ids = new Set([...html.matchAll(/ id="([\w-]+)"/g)].map((match) => match[1]));
    const links = [...html.matchAll(/href="#([\w-]+)"/g)].map((match) => match[1]);
    for (const id of [...Object.values(ROLE_CHAPTER), 'connexion', ...links])
      expect(ids).toContain(id);
  });

  it('names only buttons and fields the screens really show', () => {
    const source = join(import.meta.dirname, '..');
    const labels = plain(
      readdirSync(source)
        .filter((file) => file.startsWith('labels') && !file.includes('.test.'))
        .map((file) => readFileSync(join(source, file), 'utf8'))
        .join('\n'),
    );
    const named = [...html.matchAll(/<b class="ui"\s*>([^<]+)<\/b\s*>/g)].map((match) =>
      plain(match[1] ?? ''),
    );
    expect(named.length).toBeGreaterThan(100);
    expect(named.filter((name) => name !== 'comme ceci' && !labels.includes(name))).toEqual([]);
  });
});
