import {
  authMeSchema,
  firstPasswordStateSchema,
  type ActivateBody,
  type AuthMe,
  type FirstPasswordState,
  type LoginBody,
  type Role,
  type TotpEnrolment,
  totpEnrolmentSchema,
} from '@vente-web/shared';

import { readStationKey } from '../station-key.js';
import { apiRequest, parseResponse } from './client.js';

/** Endpoints of T-012 (CDC technique §6, `auth`). */
export const authApi = {
  async me(signal?: AbortSignal): Promise<AuthMe> {
    return parseResponse(authMeSchema, await apiRequest('/auth/me', signal ? { signal } : {}));
  },

  /** A paired device names its station by its key (T-015, RG-USR-09). */
  async login(body: LoginBody): Promise<AuthMe> {
    const stationKey = readStationKey();
    const sent = stationKey ? { ...body, stationKey } : body;
    return parseResponse(
      authMeSchema,
      await apiRequest('/auth/login', { method: 'POST', body: sent }),
    );
  },

  async logout(): Promise<void> {
    await apiRequest('/auth/logout', { method: 'POST' });
  },

  async switchRole(role: Role): Promise<AuthMe> {
    const data = await apiRequest('/auth/switch-role', { method: 'POST', body: { role } });
    return parseResponse(authMeSchema, data);
  },

  /** The owner chooses their password with the admin's one-time code; no session opens (RG-USR-10). */
  async activate(body: ActivateBody): Promise<void> {
    await apiRequest('/auth/activate', { method: 'POST', body });
  },

  /** Whether the shop's first admin still has to choose their password, and where (H95). */
  async firstPasswordState(signal: AbortSignal): Promise<FirstPasswordState> {
    const data = await apiRequest('/auth/first-password', { signal });
    return parseResponse(firstPasswordStateSchema, data).state;
  },

  async chooseFirstPassword(password: string): Promise<void> {
    await apiRequest('/auth/first-password', { method: 'POST', body: { password } });
  },

  /** Starts pairing an authenticator app, in the shop only; the current code to replace one. */
  async startTotp(code?: string): Promise<TotpEnrolment> {
    const body = code === undefined ? {} : { code };
    return parseResponse(
      totpEnrolmentSchema,
      await apiRequest('/auth/totp', { method: 'POST', body }),
    );
  },

  /** The app's first code proves it holds the key: double authentication is on (RG-USR-04). */
  async confirmTotp(code: string): Promise<void> {
    await apiRequest('/auth/totp/confirm', { method: 'POST', body: { code } });
  },
};
