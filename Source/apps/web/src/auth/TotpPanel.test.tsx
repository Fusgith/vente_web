import type { AuthMe } from '@vente-web/shared';
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { describe, expect, it } from 'vitest';

import { labels } from '../labels.js';
import { Frame } from '../shell/Frame.js';
import { StatusLineProvider } from '../shell/StatusLineProvider.js';
import { apiError, fakeApi, meFor, ok, RIJA } from '../test/fake-api.js';
import { TotpPanel } from './TotpPanel.js';

const text = labels.totp;
const START = 'POST /auth/totp';
const CONFIRM = 'POST /auth/totp/confirm';
const URI = 'otpauth://totp/Vente%20Web:boss?secret=JBSWY3DPEHPK3PXP&issuer=Vente%20Web';

function mount(handlers: Parameters<typeof fakeApi>[0], me: AuthMe) {
  const api = fakeApi(handlers);
  render(
    <StatusLineProvider>
      <Frame workspace="owner" name={labels.workspaces.owner.title}>
        <TotpPanel me={me} />
      </Frame>
    </StatusLineProvider>,
  );
  return api;
}

const owner = (options: Partial<Parameters<typeof meFor>[0]> = {}) =>
  meFor({ user: { ...RIJA, roles: ['owner'] }, activeRole: 'owner', ...options });
const panel = () => within(screen.getByRole('region', { name: text.title }));

describe('the owner pairs an authenticator app, in the shop (T-112, RG-USR-04)', () => {
  it('shows the key, then turns double authentication on with the first code', async () => {
    const api = mount(
      {
        [START]: ok({ uri: URI, secret: 'JBSWY3DPEHPK3PXP' }),
        [CONFIRM]: { status: 204, body: null },
      },
      owner(),
    );
    expect(panel().getByText(text.off)).toBeInTheDocument();
    fireEvent.click(panel().getByRole('button', { name: text.start }));

    expect(await panel().findByText('JBSW Y3DP EHPK 3PXP')).toBeInTheDocument();
    expect(panel().getByRole('link', { name: text.link })).toHaveAttribute('href', URI);
    const confirm = panel().getByRole('button', { name: text.confirm });
    expect(confirm).toBeDisabled();

    fireEvent.change(panel().getByLabelText(text.code), { target: { value: '123456' } });
    fireEvent.click(confirm);
    expect(await panel().findByText(text.on)).toBeInTheDocument();
    expect(api.callsTo(START).map((call) => call.body)).toEqual([{}]);
    expect(api.callsTo(CONFIRM).map((call) => call.body)).toEqual([{ code: '123456' }]);
  });

  it('says why a wrong code failed, and keeps the key on screen', async () => {
    mount(
      {
        [START]: ok({ uri: URI, secret: 'JBSWY3DPEHPK3PXP' }),
        [CONFIRM]: apiError(401, 'AUTH_TOTP_INVALID'),
      },
      owner(),
    );
    fireEvent.click(panel().getByRole('button', { name: text.start }));
    fireEvent.change(await panel().findByLabelText(text.code), { target: { value: '000000' } });
    fireEvent.click(panel().getByRole('button', { name: text.confirm }));
    expect(await panel().findByRole('alert')).toBeInTheDocument();
    expect(panel().getByText('JBSW Y3DP EHPK 3PXP')).toBeInTheDocument();
  });

  it('asks the old phone’s code to change phone', async () => {
    const me = owner();
    me.user.totpEnabled = true;
    const api = mount({ [START]: ok({ uri: URI, secret: 'JBSWY3DPEHPK3PXP' }) }, me);
    expect(panel().getByText(text.on)).toBeInTheDocument();
    fireEvent.click(panel().getByRole('button', { name: text.restart }));
    fireEvent.change(panel().getByLabelText(text.currentCode), { target: { value: '654321' } });
    fireEvent.click(panel().getByRole('button', { name: text.restart }));
    await waitFor(() =>
      expect(api.callsTo(START).map((call) => call.body)).toEqual([{ code: '654321' }]),
    );
  });

  it('only explains, from outside the shop', () => {
    mount({}, owner({ origin: 'REMOTE' }));
    expect(panel().getByText(text.remoteOnly)).toBeInTheDocument();
    expect(panel().queryByRole('button')).toBeNull();
  });
});
