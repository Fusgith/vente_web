import { FIRST_ADMIN_USERNAME, PASSWORD_MIN_LENGTH } from '@vente-web/shared';
import { useId, useState, type FormEvent } from 'react';

import { authApi } from '../api/auth.js';
import { errorMessage } from '../api/error-message.js';
import { firstPasswordLabels as text } from '../labels-first-password.js';
import { buttonClass } from '../ui/button.js';
import { Icon } from '../ui/Icon.js';
import { useAuth } from './context.js';

const fieldClass = 'flex flex-col gap-1.5';
const inputClass = 'h-14 w-full rounded-control border border-rule-strong bg-white px-4 text-ink';

interface FirstPasswordProps {
  /** The password is set but the session did not open: back to the ordinary login. */
  onDone: () => void;
}

/**
 * The first screen of a new shop (H95): the admin chooses their password, then their space opens.
 * Typed twice, because nobody could give the only admin a new one after a typing mistake.
 */
export function FirstPassword({ onDone }: FirstPasswordProps) {
  const { signIn } = useAuth();
  const id = useId();
  const [password, setPassword] = useState('');
  const [repeat, setRepeat] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const complete = password.length >= PASSWORD_MIN_LENGTH && repeat !== '';

  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (busy || !complete) return;
    if (password !== repeat) {
      setError(text.different);
      setRepeat('');
      return;
    }
    setBusy(true);
    setError(null);
    try {
      await authApi.chooseFirstPassword(password);
    } catch (failure) {
      setError(errorMessage(failure));
      setBusy(false);
      return;
    }
    try {
      await signIn({ username: FIRST_ADMIN_USERNAME, password });
    } catch {
      onDone();
    }
  };

  return (
    <form onSubmit={submit} className="flex flex-col gap-4">
      <h2 className="type-title flex items-center gap-3">
        <span
          aria-hidden="true"
          className="flex size-10 shrink-0 items-center justify-center rounded-full bg-frame text-white"
        >
          <Icon name="lock" className="size-5" />
        </span>
        {text.title}
      </h2>
      <p className="text-ink-2">{text.help}</p>

      <label htmlFor={`${id}-username`} className={fieldClass}>
        <span className="font-semibold">{text.username}</span>
        <input
          id={`${id}-username`}
          name="username"
          autoComplete="username"
          readOnly
          value={FIRST_ADMIN_USERNAME}
          className="h-14 w-full rounded-control border border-rule bg-transparent px-4 text-18 font-semibold text-ink"
        />
      </label>
      <div className={fieldClass}>
        <label htmlFor={`${id}-password`} className="font-semibold">
          {text.password}
        </label>
        <input
          id={`${id}-password`}
          name="password"
          type="password"
          autoComplete="new-password"
          autoFocus
          aria-describedby={`${id}-password-hint`}
          value={password}
          onChange={(event) => setPassword(event.target.value)}
          className={inputClass}
        />
        <span id={`${id}-password-hint`} className="text-14 text-ink-2">
          {text.passwordHint(PASSWORD_MIN_LENGTH)}
        </span>
      </div>
      <label htmlFor={`${id}-repeat`} className={fieldClass}>
        <span className="font-semibold">{text.repeat}</span>
        <input
          id={`${id}-repeat`}
          name="repeat"
          type="password"
          autoComplete="new-password"
          value={repeat}
          onChange={(event) => setRepeat(event.target.value)}
          className={inputClass}
        />
      </label>

      {error && (
        <p
          role="alert"
          className="flex items-start gap-2 rounded-control bg-madder-soft px-3 py-2.5 font-semibold text-madder"
        >
          <Icon name="alert" className="size-5 translate-y-px" />
          {error}
        </p>
      )}

      <button
        type="submit"
        disabled={!complete || busy}
        className={buttonClass('primary', 'lg', 'w-full')}
      >
        {busy ? text.submitting : text.submit}
      </button>
    </form>
  );
}
