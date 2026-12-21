import { TOTP_PATTERN, type AuthMe, type TotpEnrolment } from '@vente-web/shared';
import { useId, useState, type FormEvent } from 'react';

import { authApi } from '../api/auth.js';
import { errorMessage } from '../api/error-message.js';
import { labels } from '../labels.js';
import { useStatusLine } from '../shell/status-line.js';
import { buttonClass, sheetClass } from '../ui/button.js';

const text = labels.totp;
const FIELD =
  'h-12 w-40 min-w-0 rounded-control border border-rule-strong bg-white px-3 text-18 tracking-widest text-ink figures';

/** The key in groups of four: easier to type on a phone. */
const grouped = (secret: string) => secret.match(/.{1,4}/g)?.join(' ') ?? secret;

/**
 * The boss's and the admin's own authenticator (T-112, RG-USR-04, H87): paired once, in the
 * shop, with a password session; the current code replaces a phone. Without it, their access
 * from outside the shop cannot open.
 */
export function TotpPanel({ me }: { me: AuthMe }) {
  const id = useId();
  const { say } = useStatusLine();
  const [enabled, setEnabled] = useState(me.user.totpEnabled);
  const [replacing, setReplacing] = useState(false);
  const [current, setCurrent] = useState('');
  const [enrolment, setEnrolment] = useState<TotpEnrolment | null>(null);
  const [code, setCode] = useState('');
  const [busy, setBusy] = useState(false);
  const [failure, setFailure] = useState<string | null>(null);
  const inShop = me.session.origin === 'LAN' && me.session.authMethod !== 'PIN';

  const run = async (action: () => Promise<void>) => {
    setBusy(true);
    setFailure(null);
    try {
      await action();
    } catch (error) {
      setFailure(errorMessage(error));
    } finally {
      setBusy(false);
    }
  };

  const start = (event?: FormEvent) => {
    event?.preventDefault();
    void run(async () => {
      setEnrolment(await authApi.startTotp(enabled ? current : undefined));
      setCode('');
    });
  };

  const confirm = (event: FormEvent) => {
    event.preventDefault();
    void run(async () => {
      await authApi.confirmTotp(code);
      setEnabled(true);
      setEnrolment(null);
      setReplacing(false);
      setCurrent('');
      say(text.done, 'check');
    });
  };

  const cancel = () => {
    setEnrolment(null);
    setReplacing(false);
    setCurrent('');
    setFailure(null);
  };

  return (
    <section
      aria-labelledby={`${id}-title`}
      className={`${sheetClass} mx-auto mt-6 flex w-full max-w-4xl flex-col gap-3 px-4 py-3`}
    >
      <h2 id={`${id}-title`} className="type-title">
        {text.title}
      </h2>
      <p className={enabled ? 'font-semibold' : 'text-ink-2'}>{enabled ? text.on : text.off}</p>
      {failure && (
        <p role="alert" className="font-semibold text-madder">
          {failure}
        </p>
      )}
      {!inShop && <p className="text-ink-2">{text.remoteOnly}</p>}

      {inShop && !enrolment && !enabled && (
        <button
          type="button"
          disabled={busy}
          onClick={() => start()}
          className={buttonClass('primary', 'md', 'self-start')}
        >
          {busy ? text.starting : text.start}
        </button>
      )}

      {inShop && !enrolment && enabled && !replacing && (
        <button
          type="button"
          onClick={() => setReplacing(true)}
          className={buttonClass('secondary', 'md', 'self-start')}
        >
          {text.restart}
        </button>
      )}

      {inShop && !enrolment && enabled && replacing && (
        <form onSubmit={start} className="flex flex-wrap items-end gap-2">
          <label htmlFor={`${id}-current`} className="flex flex-col gap-1">
            <span className="font-semibold">{text.currentCode}</span>
            <input
              id={`${id}-current`}
              inputMode="numeric"
              autoComplete="one-time-code"
              maxLength={6}
              value={current}
              onChange={(event) => setCurrent(event.target.value.trim())}
              className={FIELD}
            />
          </label>
          <button
            type="submit"
            disabled={busy || !TOTP_PATTERN.test(current)}
            className={buttonClass('primary', 'md')}
          >
            {busy ? text.starting : text.restart}
          </button>
          <button type="button" onClick={cancel} className={buttonClass('secondary', 'md')}>
            {text.cancel}
          </button>
        </form>
      )}

      {enrolment && (
        <form onSubmit={confirm} className="flex flex-col gap-3">
          <p>{text.stepLink}</p>
          <a href={enrolment.uri} className={buttonClass('secondary', 'md', 'self-start')}>
            {text.link}
          </a>
          <p>{text.stepKey}</p>
          <p className="figures text-22 font-bold tracking-wider break-all select-all">
            {grouped(enrolment.secret)}
          </p>
          <label htmlFor={`${id}-code`} className="flex flex-col gap-1">
            <span>{text.stepCode}</span>
            <input
              id={`${id}-code`}
              inputMode="numeric"
              autoComplete="one-time-code"
              maxLength={6}
              aria-label={text.code}
              value={code}
              onChange={(event) => setCode(event.target.value.trim())}
              className={FIELD}
            />
          </label>
          <span className="flex gap-2">
            <button
              type="submit"
              disabled={busy || !TOTP_PATTERN.test(code)}
              className={buttonClass('primary', 'md')}
            >
              {busy ? text.confirming : text.confirm}
            </button>
            <button type="button" onClick={cancel} className={buttonClass('secondary', 'md')}>
              {text.cancel}
            </button>
          </span>
        </form>
      )}
    </section>
  );
}
