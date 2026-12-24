import { formatDate } from '@vente-web/shared';

import { GuideButton } from '../guide/GuideButton.js';
import { labels } from '../labels.js';
import { Frame } from '../shell/Frame.js';
import { trialDaysLeft, useTrial } from '../trial/context.js';
import { buttonClass, sheetClass } from '../ui/button.js';
import { StoreLogo } from '../ui/StoreLogo.js';
import type { ResumeHint } from './context.js';
import { PasswordLogin } from './PasswordLogin.js';

interface LoginScreenProps {
  /** Why the user is here (idle lock, expired session…), if not a plain start. */
  notice: string | null;
  resume: ResumeHint | null;
}

/**
 * One form everywhere: identifier and password, and the account opens its own space; no list
 * of names, no PIN, no role to choose (RG-USR-02, RG-USR-03, H57).
 */
export function LoginScreen({ notice, resume }: LoginScreenProps) {
  const trial = useTrial();
  const daysLeft = trialDaysLeft(trial);
  return (
    <Frame
      workspace="login"
      name={labels.login.title}
      wordmarkHeading
      note={notice ?? labels.login.instruction}
      {...(notice ? { noteIcon: 'lock' as const } : {})}
    >
      <div className={`${sheetClass} mx-auto my-auto w-full max-w-xl p-5 sm:p-6`}>
        <StoreLogo className="mx-auto mb-4 max-h-24" />
        <PasswordLogin initialUsername={resume?.username ?? ''} />
        <GuideButton
          chapter="connexion"
          label={labels.guide.openFromLogin}
          className={buttonClass('link', 'md', 'mt-3 -ml-4')}
        />
        {trial?.state === 'other-pc' && trial.expires && (
          <p className="mt-5 border-t border-rule pt-4 font-semibold text-ink">
            {labels.trial.otherPc(formatDate(trial.expires))}
          </p>
        )}
        {daysLeft !== null && trial?.expires && (
          // The last days of a trial (H82): the shop asks for the full version in time.
          <p className="mt-5 border-t border-rule pt-4 text-ink-2">
            {labels.trial.endsOn(formatDate(trial.expires), daysLeft)}
          </p>
        )}
      </div>
    </Frame>
  );
}
