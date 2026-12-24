import type { UserAccount } from '@vente-web/shared';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { describe, expect, it } from 'vitest';

import { adminLabels } from '../labels-admin.js';
import { labels } from '../labels.js';
import { RealtimeProvider } from '../realtime/RealtimeProvider.js';
import { StatusLineProvider } from '../shell/StatusLineProvider.js';
import { fakeApi, meFor, ok, RIJA } from '../test/fake-api.js';
import { AdminWorkspace } from './AdminWorkspace.js';

const text = adminLabels;
const ME = meFor({ user: { ...RIJA, roles: ['admin'] }, activeRole: 'admin' });
const ACCOUNT = {
  id: '0192a4f0-0000-7000-8000-000000000601',
  username: 'x',
  fullName: 'X',
  ticketLetter: null,
  isActive: true,
  hasPassword: true,
  passwordChangeRequired: false,
  totpEnabled: false,
  lockedUntil: null,
};

function mount(roles: UserAccount['roles'], legal: Record<string, string>) {
  const api = fakeApi({
    'GET /settings': ok({ values: { 'store.legal': legal } }),
    'GET /users': ok({ users: [{ ...ACCOUNT, roles }] }),
    'GET /products?page=1': ok({ items: [], total: 0 }),
  });
  render(
    <RealtimeProvider me={ME}>
      <StatusLineProvider>
        <AdminWorkspace me={ME} />
      </StatusLineProvider>
    </RealtimeProvider>,
  );
  return api;
}

const step = (title: string) => {
  const item = screen.getByRole('heading', { name: new RegExp(title) }).closest('li');
  if (!item) throw new Error(`no step ${title}`);
  return within(item);
};
const tab = (name: string) => screen.getByRole('tab', { name });

describe('the admin’s space (H94)', () => {
  it('opens on what is left to set up, checked against the shop itself', async () => {
    mount(['admin', 'manager', 'sales', 'warehouse', 'owner'], { name: 'Rasoa', address: 'Lot 1' });

    await waitFor(() => expect(step(text.start.store.title).getByText('Fait')).toBeVisible());
    const accounts = step(text.start.accounts.title);
    expect(await accounts.findByText(text.start.accounts.missing('caissier'))).toBeVisible();
    expect(accounts.getByText(text.start.todo)).toBeVisible();
    expect(await step(text.start.products.title).findByText(text.start.todo)).toBeVisible();
    expect(step(text.start.devices.title).getByText(text.start.optional)).toBeVisible();

    fireEvent.click(accounts.getByRole('button', { name: text.start.accounts.go }));
    expect(tab(text.tabs.accounts)).toHaveAttribute('aria-selected', 'true');
    expect(await screen.findByRole('region', { name: labels.accounts.title })).toBeVisible();
    expect(screen.queryByRole('region', { name: text.start.title })).not.toBeInTheDocument();
  });

  it('reads the log only once its tab is opened, and moves with the arrow keys', async () => {
    const api = mount(['admin'], {});
    await step(text.start.store.title).findByText(text.start.todo);
    const calls = () => api.calls.filter((call) => call.path.includes('audit')).length;
    expect(calls()).toBe(0);
    fireEvent.keyDown(tab(text.tabs.start), { key: 'End' });
    expect(tab(text.tabs.security)).toHaveFocus();
    fireEvent.keyDown(tab(text.tabs.security), { key: 'ArrowLeft' });
    expect(tab(text.tabs.log)).toHaveAttribute('aria-selected', 'true');
    await waitFor(() => expect(calls()).toBeGreaterThan(0));
  });
});
