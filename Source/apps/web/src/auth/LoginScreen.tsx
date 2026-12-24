import { FIRST_ADMIN_USERNAME, formatDate, type FirstPasswordState } from '@vente-web/shared';
import { useEffect, useState } from 'react';

import { authApi } from '../api/auth.js';
import { GuideButton } from '../guide/GuideButton.js';
import { labels } from '../labels.js';
import { firstPasswordLabels } from '../labels-first-password.js';
import { Frame } from '../shell/Frame.js';
import { trialDaysLeft, useTrial } from '../trial/context.js';
import { buttonClass, sheetClass } from '../ui/button.js';
import { StoreLogo } from '../ui/StoreLogo.js';
import type { ResumeHint } from './context.js';
import { FirstPassword } from './FirstPassword.js';
import { PasswordLogin } from './PasswordLogin.js';

/** Asked once; without an answer the ordinary login is the right screen anyway. */
function useFirstPassword() {
  const [state, setState] = useState<FirstPasswordState | 'chosen'>('done');
  useEffect(() => {
    const request = new AbortController();
    authApi.firstPasswordState(request.signal).then(setState, () => {});
    return () => request.abort();
  }, []);
  return [state, setState] as const;
}

interface LoginScreenProps {
  /** Why the user is here (idle lock, expired session…), if not a plain start. */
  notice: string | null;
  resume: ResumeHint | null;
}

/**
 * One form everywhere: identifier and password, and the account opens its own space; no list
 * of names, no PIN, no role to choose (RG-USR-02, RG-USR-03, H57). In a new shop, the server PC
 * first asks the admin to choose their password (H95).
 */
export function LoginScreen({ notice, resume }: LoginScreenProps) {
  const trial = useTrial();
  const daysLeft = trialDaysLeft(trial);
  const [firstPassword, setFirstPassword] = useFirstPassword();
  const instruction =
    firstPassword === 'here' ? firstPasswordLabels.instruction : labels.login.instruction;
  const username = firstPassword === 'chosen' ? FIRST_ADMIN_USERNAME : (resume?.username ?? '');
  return (
    <Frame
      workspace="login"
      name={labels.login.title}
      wordmarkHeading
      note={notice ?? instruction}
      {...(notice ? { noteIcon: 'lock' as const } : {})}
    >
      <div className={`${sheetClass} mx-auto my-auto w-full max-w-xl p-5 sm:p-6`}>
        <StoreLogo className="mx-auto mb-4 max-h-24" />
        {firstPassword === 'here' ? (
          <FirstPassword onDone={() => setFirstPassword('chosen')} />
        ) : (
          <>
            {firstPassword === 'elsewhere' && (
              <p className="mb-4 rounded-control bg-indigo-soft px-3 py-2.5 text-ink">
                {firstPasswordLabels.elsewhere}
              </p>
            )}
            <PasswordLogin initialUsername={username} />
          </>
        )}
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
