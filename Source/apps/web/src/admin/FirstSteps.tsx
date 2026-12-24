import { ROLE_LABELS, ROLES, type Role } from '@vente-web/shared';
import { useEffect, useState, type ReactNode } from 'react';

import { productsApi } from '../api/products.js';
import { settingsApi } from '../api/settings.js';
import { usersApi } from '../api/users.js';
import { adminLabels } from '../labels-admin.js';
import { buttonClass, sheetClass } from '../ui/button.js';
import { Icon } from '../ui/Icon.js';
import type { AdminTab } from './AdminWorkspace.js';

const text = adminLabels.start;

/** null: still being read, or the server did not answer; the step then claims nothing. */
interface Progress {
  store: boolean | null;
  /** Roles no active account able to log in holds yet. */
  missingRoles: Role[] | null;
  products: boolean | null;
}

async function readStore(): Promise<boolean> {
  const legal = ((await settingsApi.read())['store.legal'] ?? {}) as Record<string, unknown>;
  return [legal.name, legal.address].every((part) => String(part ?? '').trim() !== '');
}

async function readMissingRoles(): Promise<Role[]> {
  const usable = (await usersApi.list()).filter((user) => user.isActive && user.hasPassword);
  return ROLES.filter((role) => !usable.some((user) => user.roles.includes(role)));
}

const readProducts = async () => (await productsApi.list('', false)).items.length > 0;

/** The address the other devices open: this page's own, unless read on the server itself. */
function tabletAddress(): string | null {
  const { hostname, origin } = window.location;
  return ['localhost', '127.0.0.1', '[::1]'].includes(hostname) ? null : origin;
}

/**
 * The first opening (H94): what is left to set up before the first sale, why, and where. Each
 * step is checked against what the shop really holds, never ticked by hand.
 */
export function FirstSteps({ onOpen }: { onOpen: (tab: AdminTab) => void }) {
  const [progress, setProgress] = useState<Progress>({
    store: null,
    missingRoles: null,
    products: null,
  });

  useEffect(() => {
    let live = true;
    const read = <Key extends keyof Progress>(key: Key, call: Promise<Progress[Key]>) =>
      call.then(
        (value) => live && setProgress((current) => ({ ...current, [key]: value })),
        () => undefined,
      );
    void read('store', readStore());
    void read('missingRoles', readMissingRoles());
    void read('products', readProducts());
    return () => {
      live = false;
    };
  }, []);

  const { store, missingRoles, products } = progress;
  const accounts = missingRoles && missingRoles.length === 0;
  const address = tabletAddress();
  return (
    <section
      aria-labelledby="first-steps"
      className={`${sheetClass} mx-auto mt-6 flex w-full max-w-4xl flex-col gap-3 px-4 pt-3 pb-4`}
    >
      <header className="flex flex-col gap-1">
        <h2 id="first-steps" className="type-title">
          {text.title}
        </h2>
        <p className="text-ink-2">{store && accounts && products ? text.ready : text.help}</p>
      </header>
      <ol className="flex flex-col">
        <Step
          number={1}
          done={store}
          title={text.store.title}
          go={text.store.go}
          onGo={() => onOpen('store')}
        >
          <p>{text.store.why}</p>
        </Step>
        <Step
          number={2}
          done={accounts}
          title={text.accounts.title}
          go={text.accounts.go}
          onGo={() => onOpen('accounts')}
        >
          <p>{text.accounts.why}</p>
          {!!missingRoles?.length && (
            <p className="font-semibold text-ink">
              {text.accounts.missing(
                missingRoles.map((role) => ROLE_LABELS[role].toLowerCase()).join(', '),
              )}
            </p>
          )}
        </Step>
        <Step
          number={3}
          done={products}
          title={text.products.title}
          go={text.products.go}
          onGo={() => onOpen('products')}
        >
          <p>{text.products.why}</p>
        </Step>
        <Step
          number={4}
          title={text.devices.title}
          go={text.devices.go}
          onGo={() => onOpen('devices')}
        >
          <p>{address ? text.devices.address(address) : text.devices.addressElsewhere}</p>
          <p>{text.devices.why}</p>
        </Step>
      </ol>
    </section>
  );
}

interface StepProps {
  number: number;
  /** Left out: an optional step. */
  done?: boolean | null;
  title: string;
  go: string;
  onGo: () => void;
  children: ReactNode;
}

function Step({ number, done, title, go, onGo, children }: StepProps) {
  const state =
    done === undefined
      ? text.optional
      : done === null
        ? text.unknown
        : done
          ? text.done
          : text.todo;
  return (
    <li className="flex flex-wrap items-center gap-x-4 gap-y-2 border-t border-rule py-4">
      <div className="flex min-w-0 flex-1 basis-80 flex-col gap-1">
        <h3 className="type-lead flex flex-wrap items-center gap-x-3 font-bold">
          {number}. {title}
          <span
            className={`inline-flex items-center gap-1 text-14 ${done === false ? 'text-madder' : 'text-ink-2'}`}
          >
            {done && <Icon name="check" />}
            {state}
          </span>
        </h3>
        <div className="flex flex-col gap-1 text-ink-2">{children}</div>
      </div>
      <button
        type="button"
        onClick={onGo}
        className={buttonClass(done === false ? 'primary' : 'secondary', 'md')}
      >
        {go}
      </button>
    </li>
  );
}
