import { labels } from '../labels.js';
import { Frame } from '../shell/Frame.js';
import { buttonClass, sheetClass } from '../ui/button.js';
import { Icon } from '../ui/Icon.js';

interface TrialScreenProps {
  reason: 'ended' | 'clock';
  /** Once the unlimited version is installed or the clock set right. */
  onRetry(): void;
}

/** The lock screen of a trial version that ended (T-105, ADR-0012): why, and what to do. */
export function TrialScreen({ reason, onRetry }: TrialScreenProps) {
  const { title, todo } = labels.trial.reasons[reason];
  return (
    <Frame workspace="login" name={labels.trial.title} wordmarkHeading note={labels.trial.dataKept}>
      <div
        className={`${sheetClass} mx-auto my-auto flex w-full max-w-xl flex-col gap-4 p-5 sm:p-6`}
      >
        <h2 className="type-title flex items-center gap-3">
          <span
            aria-hidden="true"
            className="flex size-10 shrink-0 items-center justify-center rounded-full bg-frame text-white"
          >
            <Icon name="lock" className="size-5" />
          </span>
          {title}
        </h2>
        <p className="text-ink-2">{todo}</p>
        <button type="button" onClick={onRetry} className={buttonClass('primary', 'lg', 'w-full')}>
          {labels.trial.retry}
        </button>
      </div>
    </Frame>
  );
}
