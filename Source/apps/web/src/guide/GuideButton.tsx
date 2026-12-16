import { useState, type SyntheticEvent } from 'react';

import { ACTIVITY_EVENTS } from '../auth/useIdleLock.js';
import { labels } from '../labels.js';
import { Icon } from '../ui/Icon.js';
import { Sheet } from '../ui/Sheet.js';
import type { GuideChapter } from './chapters.js';

interface GuideButtonProps {
  /** Where the guide opens: the work of the person asking. */
  chapter: GuideChapter;
  className: string;
  label?: string;
}

/**
 * Opens the user guide (T-107) over the current screen: the quote or the payment in progress
 * stays underneath, untouched. The guide is one static page, shown in a frame.
 */
export function GuideButton({ chapter, className, label = labels.guide.open }: GuideButtonProps) {
  const [open, setOpen] = useState(false);

  // What happens inside a frame never reaches the window: without this, reading the guide would
  // count as idleness and lock the session (RG-USR-03), and Escape would not close the sheet.
  const onLoad = (event: SyntheticEvent<HTMLIFrameElement>) => {
    const inside = event.currentTarget.contentWindow;
    if (!inside) return;
    for (const name of ACTIVITY_EVENTS) {
      inside.addEventListener(name, () => window.dispatchEvent(new Event('pointerdown')), {
        passive: true,
      });
    }
    inside.addEventListener('keydown', (key) => {
      if (key.key === 'Escape') setOpen(false);
    });
  };

  return (
    <>
      <button type="button" onClick={() => setOpen(true)} className={className}>
        <Icon name="book" className="size-5" />
        {label}
      </button>
      {open && (
        <Sheet
          title={labels.guide.title}
          closeLabel={labels.guide.close}
          onClose={() => setOpen(false)}
          width="xl"
        >
          <iframe
            src={`/guide.html#${chapter}`}
            title={labels.guide.title}
            onLoad={onLoad}
            // The sheet's whole body: its padding is undone, its header and borders deducted.
            className="-m-5 block h-[calc(100dvh-99px)] w-[calc(100%+40px)] max-w-none border-0"
          />
        </Sheet>
      )}
    </>
  );
}
