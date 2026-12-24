import type { AuthMe } from '@vente-web/shared';
import { useState } from 'react';

import { TotpPanel } from '../auth/TotpPanel.js';
import { adminLabels } from '../labels-admin.js';
import { labels } from '../labels.js';
import { AuditLogPanel } from '../manager/AuditLogPanel.js';
import { ExportsPanel } from '../manager/ExportsPanel.js';
import { ImportsPanel } from '../manager/ImportsPanel.js';
import { ReservationDaysPanel } from '../owner/ReservationDaysPanel.js';
import { sheetClass } from '../ui/button.js';
import { StoreLogo } from '../ui/StoreLogo.js';
import { Tabs } from '../ui/Tabs.js';
import { AccountsPanel } from './AccountsPanel.js';
import { FirstSteps } from './FirstSteps.js';
import { SalesDiscountPanel } from './SalesDiscountPanel.js';
import { SettingsPanel } from './SettingsPanel.js';
import { StationsPanel } from './StationsPanel.js';

const text = adminLabels;
export type AdminTab = keyof typeof text.tabs;

/**
 * The admin's space (H94): one tab per question instead of one long page, the first one telling
 * what is left to set up. The log is read by pages, in its own tab, only when opened (RG-AUD-01).
 */
export function AdminWorkspace({ me }: { me: AuthMe }) {
  const [active, setActive] = useState<AdminTab>('start');
  const { tabs } = text;
  return (
    <div className="flex flex-col pb-8">
      <header className="mx-auto mt-8 w-full max-w-4xl px-4">
        <h1 className="type-title">{labels.workspaces.admin.title}</h1>
      </header>
      <Tabs<AdminTab>
        label={text.tabsLabel}
        active={active}
        onChange={setActive}
        items={[
          {
            id: 'start',
            label: tabs.start,
            content: <FirstSteps onOpen={setActive} />,
            fresh: true,
          },
          {
            id: 'store',
            label: tabs.store,
            content: (
              <>
                {/* CDC métier §13: what the shop prints. */}
                <SettingsPanel part="store" />
                <StoreLogoPanel />
              </>
            ),
          },
          // Annexe B, RG-USR-06: the admin manages the accounts, never deletes one.
          { id: 'accounts', label: tabs.accounts, content: <AccountsPanel /> },
          {
            id: 'products',
            label: tabs.products,
            content: (
              <>
                {/* RG-IMP-08: the admin imports the catalog too, never an inventory. */}
                <ImportsPanel canStocktake={false} />
                {/* RG-EXP-01 à 03: the Excel exports the role may take. */}
                <ExportsPanel role="admin" />
              </>
            ),
          },
          {
            id: 'sales',
            label: tabs.sales,
            content: (
              <>
                {/* RG-STK-02 (H45): how long a validated order keeps its goods. */}
                <ReservationDaysPanel />
                {/* H60: whether the salesperson discounts at all. */}
                <SalesDiscountPanel />
                <SettingsPanel part="sales" />
              </>
            ),
          },
          {
            id: 'devices',
            label: tabs.devices,
            content: (
              <>
                {/* RG-USR-09 (H71): the shop’s stations and the pairing of its devices. */}
                <StationsPanel />
                <SettingsPanel part="devices" />
              </>
            ),
          },
          // RG-AUD-01: who did what, read only.
          { id: 'log', label: tabs.log, content: <AuditLogPanel />, fresh: true },
          // RG-USR-04 (T-112): the admin's own authenticator, for access from outside the shop.
          { id: 'security', label: tabs.security, content: <TotpPanel me={me} /> },
        ]}
      />
    </div>
  );
}

function StoreLogoPanel() {
  return (
    <section
      aria-labelledby="store-logo"
      className={`${sheetClass} mx-auto mt-6 flex w-full max-w-4xl flex-col gap-3 px-4 pt-3 pb-4`}
    >
      <h2 id="store-logo" className="type-title">
        {text.storeLogo.title}
      </h2>
      <p className="text-ink-2">{text.storeLogo.help}</p>
      <StoreLogo
        className="max-h-32 self-start"
        fallback={<p className="font-semibold">{text.storeLogo.none}</p>}
      />
    </section>
  );
}
