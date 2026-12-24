import type { Role } from '@vente-web/shared';

/** The admin's space (H94): its tabs, the first steps, and what each thing is for. */
export const adminLabels = {
  tabsLabel: 'Rubriques de l’administration',
  tabs: {
    start: 'Premiers pas',
    store: 'Magasin',
    accounts: 'Comptes',
    products: 'Articles',
    sales: 'Règles de vente',
    devices: 'Appareils',
    log: 'Journal',
    security: 'Ma sécurité',
  },
  start: {
    title: 'Préparer le magasin',
    help: 'Trois étapes suffisent pour commencer à vendre ; la quatrième peut attendre. Tout se modifie plus tard.',
    ready: 'Le magasin est prêt : chaque personne peut se connecter avec son compte.',
    done: 'Fait',
    todo: 'À faire',
    optional: 'Facultatif',
    unknown: 'Non vérifié',
    store: {
      title: 'Remplir la fiche du magasin',
      why: 'Le nom, l’adresse, le téléphone, le NIF et le STAT s’impriment en haut de chaque devis et de chaque facture.',
      go: 'Remplir la fiche',
    },
    accounts: {
      title: 'Créer un compte par personne',
      why: 'Chacun se connecte avec son compte et ne voit que son travail. Une même personne peut tenir plusieurs rôles avec un seul compte.',
      missing: (roles: string) => `Personne ne peut encore se connecter comme : ${roles}.`,
      go: 'Créer les comptes',
    },
    products: {
      title: 'Charger les articles',
      why: 'Un fichier Excel apporte d’un coup les articles, leurs unités de vente et leurs prix. Le modèle à remplir se télécharge au même endroit. Le stock de départ se saisit ensuite, avec le compte du responsable.',
      go: 'Importer les articles',
    },
    devices: {
      title: 'Ouvrir l’application sur les autres appareils',
      address: (url: string) =>
        `Sur chaque tablette ou caisse reliée au même réseau, ouvrez ${url} dans le navigateur.`,
      addressElsewhere:
        'Sur chaque tablette ou caisse reliée au même réseau, ouvrez l’adresse affichée par la fenêtre «\u00a0Gestion du magasin\u00a0» de ce PC.',
      why: 'Rien d’autre n’est obligatoire. Vous pouvez en plus réserver un appareil à un travail (par exemple la caisse) : c’est l’«\u00a0appairage\u00a0».',
      go: 'Voir les appareils',
    },
  },
  storeLogo: {
    title: 'Logo du magasin',
    help: 'Il s’imprime sur les devis et les factures, et s’affiche sur l’écran de connexion. Il se choisit dans l’outil de distribution, à la construction de l’installation.',
    none: 'Aucun logo du magasin dans cette installation.',
  },
  /** What each role does, in one line, under its checkbox. */
  roleHints: {
    admin: 'règle l’application et crée les comptes',
    manager: 'tient les articles et le stock, suit les ventes',
    sales: 'conseille le client, fait les devis et les commandes',
    cashier: 'encaisse et remet la facture',
    warehouse: 'prépare et livre les commandes payées',
    owner: 'suit le magasin, même à distance, et accorde les remises',
  } satisfies Record<Role, string>,
};
