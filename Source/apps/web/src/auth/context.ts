import type { AuthMe, LoginBody, Role } from '@vente-web/shared';
import { createContext, use } from 'react';

/** The identifier kept on the login screen after an idle lock. */
export interface ResumeHint {
  username: string;
}

export type AuthState =
  | { status: 'loading' }
  | { status: 'anonymous'; notice: string | null; resume: ResumeHint | null }
  | { status: 'authenticated'; me: AuthMe };

export interface AuthContextValue {
  state: AuthState;
  /** Rejects with an `ApiError` the login screen shows. */
  signIn(body: LoginBody): Promise<void>;
  signOut(): Promise<void>;
  lock(): void;
  /** Rejects with an `ApiError`. */
  switchRole(role: Role): Promise<void>;
  /** Called on user activity; pings the server at most once a minute. */
  keepAlive(): void;
}

export const AuthContext = createContext<AuthContextValue | null>(null);

export function useAuth(): AuthContextValue {
  const value = use(AuthContext);
  if (!value) throw new Error('useAuth outside AuthProvider');
  return value;
}
