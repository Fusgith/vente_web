import type { Role } from '@vente-web/shared';

/** Chapters of `guide/index.html`, by the id of their section. */
export type GuideChapter =
  'connexion' | 'commercial' | 'caisse' | 'livraison' | 'responsable' | 'boss' | 'admin';

/** The guide opens at the chapter of the active role. */
export const ROLE_CHAPTER: Record<Role, GuideChapter> = {
  sales: 'commercial',
  cashier: 'caisse',
  warehouse: 'livraison',
  manager: 'responsable',
  owner: 'boss',
  admin: 'admin',
};
