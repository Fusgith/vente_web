import { writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

import type { Browser, Locator, Page } from '@playwright/test';

/** The pictures sit next to the guide that shows them (T-107). */
export const OUT = resolve('apps', 'web', 'guide');
/** A shop tablet held sideways; the owner reads the application on a phone. */
export const TABLET = { width: 1280, height: 800 };
export const PHONE = { width: 390, height: 780 };

export interface ShotOptions {
  /** Picture only this part of the screen (a window, a panel), with a little margin. */
  of?: Locator;
  /** What to touch, in order: each one is ringed and numbered as in the guide's steps. */
  marks?: readonly Locator[];
  /** Rings without numbers: neighbours too close for the badges. */
  plain?: boolean;
  /** A tall panel, or a screen empty below, is cut there (CSS pixels). */
  maxHeight?: number;
}

const MARGIN = 14;

/** Draws the rings above everything, open windows included (the browser's top layer). */
async function ring(page: Page, marks: readonly Locator[], numbered: boolean) {
  const boxes = [];
  for (const mark of marks) {
    const box = await mark.first().boundingBox({ timeout: 5_000 });
    if (!box) throw new Error(`Repère introuvable : ${String(mark)}`);
    boxes.push(box);
  }
  await page.evaluate(
    ({ rings, numbered }) => {
      const layer = document.createElement('div');
      layer.id = 'guide-rings';
      layer.popover = 'manual';
      layer.style.cssText =
        'position:fixed;inset:0;width:100vw;height:100vh;margin:0;border:0;padding:0;background:transparent;overflow:visible;pointer-events:none';
      rings.forEach((box, index) => {
        const x = Math.max(1, box.x - 5);
        const y = Math.max(1, box.y - 5);
        const right = Math.min(innerWidth - 1, box.x + box.width + 5);
        const frame = document.createElement('div');
        frame.style.cssText = `position:absolute;left:${x}px;top:${y}px;width:${right - x}px;height:${box.y + box.height + 5 - y}px;box-sizing:border-box;border:4px solid #f5b301;border-radius:10px;outline:2px solid #1b1e3f`;
        const badge = document.createElement('div');
        badge.textContent = String(index + 1);
        // Astride the left edge: the label above and the text inside stay readable.
        const left = Math.max(2, box.x - 23);
        const top = Math.max(2, box.y + box.height / 2 - 15);
        badge.style.cssText = `position:absolute;left:${left}px;top:${top}px;width:30px;height:30px;box-sizing:border-box;border:2px solid #1b1e3f;border-radius:15px;background:#f5b301;color:#1b1e3f;font:800 17px/26px system-ui,sans-serif;text-align:center`;
        layer.append(frame, ...(numbered ? [badge] : []));
      });
      document.body.append(layer);
      layer.showPopover();
    },
    { rings: boxes, numbered },
  );
}

/** One picture of the guide, as WebP: Playwright only writes PNG, the browser converts. */
export async function shot(page: Page, name: string, options: ShotOptions = {}) {
  const { of, marks = [], plain = false, maxHeight } = options;
  const size = page.viewportSize()!;
  let clip = maxHeight ? { x: 0, y: 0, width: size.width, height: maxHeight } : undefined;
  if (of) {
    // The app scrolls inside its own frame: the screen grows to hold a panel taller than it.
    const height = Math.ceil((await of.boundingBox())?.height ?? 0) + 400;
    if (height > size.height) await page.setViewportSize({ width: size.width, height });
    // Centred: the application's bottom band would otherwise cover the end of it.
    await of.evaluate((element) => element.scrollIntoView({ block: 'center' }));
    await page.waitForTimeout(150);
    const box = (await of.boundingBox())!;
    const x = Math.max(0, box.x - MARGIN);
    const y = Math.max(0, box.y - MARGIN);
    clip = {
      x,
      y,
      width: Math.min(page.viewportSize()!.width - x, box.x + box.width + MARGIN - x),
      height: Math.min(maxHeight ?? 1_400, box.y + box.height + MARGIN - y),
    };
  }
  if (marks.length > 0) await ring(page, marks, marks.length > 1 && !plain);
  const png = await page.screenshot({ animations: 'disabled', ...(clip ? { clip } : {}) });
  await page.evaluate(() => document.getElementById('guide-rings')?.remove());
  await page.setViewportSize(size);
  writeFileSync(join(OUT, `${name}.webp`), await toWebp(page.context().browser()!, png));
}

async function toWebp(browser: Browser, png: Buffer): Promise<Buffer> {
  const page = await browser.newPage();
  const url = await page.evaluate(async (base64) => {
    const image = new Image();
    image.src = `data:image/png;base64,${base64}`;
    await image.decode();
    const canvas = document.createElement('canvas');
    canvas.width = image.naturalWidth;
    canvas.height = image.naturalHeight;
    canvas.getContext('2d')!.drawImage(image, 0, 0);
    return canvas.toDataURL('image/webp', 0.82);
  }, png.toString('base64'));
  await page.close();
  return Buffer.from(url.slice(url.indexOf(',') + 1), 'base64');
}
