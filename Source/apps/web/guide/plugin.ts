import { readFileSync } from 'node:fs';
import { join } from 'node:path';

import type { Plugin } from 'vite';

/**
 * The user guide as one HTML file (T-107): `index.html` with every picture inlined, so it opens
 * in the application, offline, or from a double-click on the file alone.
 */
export function guideHtml(): string {
  return readFileSync(join(import.meta.dirname, 'index.html'), 'utf8').replace(
    /src="([\w-]+\.webp)"/g,
    (_match, file: string) =>
      `src="data:image/webp;base64,${readFileSync(join(import.meta.dirname, file), 'base64')}"`,
  );
}

/** Serves /guide.html in development and writes it next to the application at build time. */
export const userGuide: Plugin = {
  name: 'user-guide',
  configureServer(server) {
    server.middlewares.use('/guide.html', (_request, response) => {
      response.setHeader('Content-Type', 'text/html; charset=utf-8');
      response.end(guideHtml());
    });
  },
  generateBundle() {
    this.emitFile({ type: 'asset', fileName: 'guide.html', source: guideHtml() });
  },
};
