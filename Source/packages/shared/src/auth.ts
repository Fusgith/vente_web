/**
 * Authentication contracts shared by the API and the PWA (CDC métier §3.2, CDC technique §2.2/§8).
 * Only shapes and rules live here; the API owns the enforcement.
 */
import { z } from 'zod';

/** Fixed roles (RG-USR-01): the admin assigns them, never creates new ones. */
export const ROLES = ['admin', 'manager', 'sales', 'cashier', 'warehouse', 'owner'] as const;
export type Role = (typeof ROLES)[number];

/** Roles working on shared stations in the shop, never remote (T3). */
export const OPERATIONAL_ROLES = ['sales', 'cashier', 'warehouse', 'manager'] as const;
export type OperationalRole = (typeof OPERATIONAL_ROLES)[number];

/** Roles allowed outside the shop, with password + TOTP (RG-USR-04). */
export const REMOTE_ROLES = ['owner', 'admin'] as const;
export type RemoteRole = (typeof REMOTE_ROLES)[number];

export function isOperationalRole(role: Role): role is OperationalRole {
  return (OPERATIONAL_ROLES as readonly Role[]).includes(role);
}

export function isRemoteRole(role: Role): role is RemoteRole {
  return (REMOTE_ROLES as readonly Role[]).includes(role);
}

/** Where a request comes from: the shop network or the tunnel (CDC technique §2.2). */
export const ACCESS_ORIGINS = ['LAN', 'REMOTE'] as const;
export type AccessOrigin = (typeof ACCESS_ORIGINS)[number];

/** How a session was opened; `PIN` only on sessions opened before H57 (RG-USR-03). */
export const AUTH_METHODS = ['PIN', 'PASSWORD', 'PASSWORD_TOTP'] as const;
export type AuthMethod = (typeof AUTH_METHODS)[number];

/** Password length (decision H19). */
export const PASSWORD_MIN_LENGTH = 10;
export const PASSWORD_MAX_LENGTH = 128;
/** TOTP: 6 digits, 30 s (RG-USR-04, RFC 6238). */
export const TOTP_PATTERN = /^\d{6}$/;
export const USERNAME_MAX_LENGTH = 64;

export const roleSchema = z.enum(ROLES);
export const accessOriginSchema = z.enum(ACCESS_ORIGINS);
export const authMethodSchema = z.enum(AUTH_METHODS);
export const passwordSchema = z.string().min(PASSWORD_MIN_LENGTH).max(PASSWORD_MAX_LENGTH);
export const totpCodeSchema = z.string().regex(TOTP_PATTERN);

const usernameSchema = z.string().trim().min(1).max(USERNAME_MAX_LENGTH);
/** A secret typed at login or to confirm one: validated for shape only, never for strength. */
export const typedSecretSchema = z.string().min(1).max(PASSWORD_MAX_LENGTH);

/**
 * Login everywhere: identifier and password, nothing else to choose (RG-USR-02, RG-USR-03, H57);
 * the API opens the account's role. A TOTP code is required for owner/admin outside the shop
 * (RG-USR-04). A password set by the admin is replaced by `newPassword` at that login (H20).
 */
export const loginBodySchema = z
  .object({
    username: usernameSchema,
    password: typedSecretSchema,
    totp: totpCodeSchema.optional(),
    newPassword: passwordSchema.optional(),
    /**
     * The key this device received when the admin paired it to its station (T-015, RG-USR-09):
     * the station is never taken from a bare id, which anyone could send.
     */
    stationKey: z.string().min(1).max(64).optional(),
  })
  .strict();
export type LoginBody = z.infer<typeof loginBodySchema>;

export const switchRoleBodySchema = z.object({ role: roleSchema }).strict();
export type SwitchRoleBody = z.infer<typeof switchRoleBodySchema>;

/** Self-service credential changes: the current secret is always re-verified (H20). */
export const changePasswordBodySchema = z
  .object({ current: typedSecretSchema, password: passwordSchema })
  .strict();
/** A password set by the admin (annexe B: comptes — admin only; H57). */
export const setPasswordBodySchema = z.object({ password: passwordSchema }).strict();

/** The shop's first account (H95): the installation asks for a full name only. */
export const FIRST_ADMIN_USERNAME = 'admin';
/**
 * Whether the first admin still has to choose their password (H95): on this device (the server
 * PC), on another one, or never again.
 */
export const firstPasswordStateSchema = z.object({ state: z.enum(['done', 'here', 'elsewhere']) });
export type FirstPasswordState = z.infer<typeof firstPasswordStateSchema>['state'];

/** TOTP enrolment: a current code is required when TOTP is already active. */
export const totpEnrolBodySchema = z.object({ code: totpCodeSchema.optional() }).strict();
export const totpConfirmBodySchema = z.object({ code: totpCodeSchema }).strict();

/** Payload of `GET /auth/me`, also returned by login and switch-role. */
export const authMeSchema = z.object({
  user: z.object({
    id: z.uuid(),
    username: z.string(),
    fullName: z.string(),
    roles: z.array(roleSchema),
    totpEnabled: z.boolean(),
  }),
  session: z.object({
    activeRole: roleSchema,
    origin: accessOriginSchema,
    authMethod: authMethodSchema,
    stationId: z.uuid().nullable(),
    expiresAt: z.iso.datetime(),
    /** Minutes of inactivity after which the session is dropped server-side (H19). */
    idleMinutes: z.number().int().positive(),
  }),
});
export type AuthMe = z.infer<typeof authMeSchema>;

/** Result of `POST /auth/totp`: what the authenticator app needs (QR from `uri`). */
export const totpEnrolmentSchema = z.object({ uri: z.string(), secret: z.string() });
export type TotpEnrolment = z.infer<typeof totpEnrolmentSchema>;
