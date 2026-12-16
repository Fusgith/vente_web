/** Trial and unlimited versions: lock screen and login notice (T-105, T-108): `labels.trial`. */
export const trialLabels = {
  title: 'Application verrouillée',
  dataKept: 'Les données du magasin restent sur le serveur, rien n’est effacé.',
  /** Why the application is locked, by the server's state, and what to do. */
  reasons: {
    ended: {
      title: 'La période d’essai est terminée.',
      todo: 'Pour continuer, demandez la version complète au fournisseur de l’application. Elle s’installe par-dessus celle-ci et reprend vos données.',
    },
    'other-pc-ended': {
      title: 'Cette version appartient à un autre PC.',
      todo: 'Demandez au fournisseur de l’application une version pour ce PC serveur. Elle s’installe par-dessus celle-ci et reprend vos données.',
    },
    altered: {
      title: 'Des fichiers de l’application ont été modifiés.',
      todo: 'Réinstallez le dossier d’origine, ou demandez-le au fournisseur de l’application.',
    },
    clock: {
      title: 'L’horloge du serveur retarde.',
      todo: 'Remettez la date et l’heure exactes sur le PC serveur.',
    },
  },
  retry: 'Réessayer',
  /** Login screen, an unlimited version started on another PC than its own (H85). */
  otherPc: (date: string) =>
    `Version installée sur un autre PC que le sien : elle s’arrête après le ${date}. Demandez une version pour ce PC au fournisseur.`,
  /** Login screen, the last days of a trial (H82). */
  endsOn: (date: string, days: number) =>
    days <= 1
      ? `Version d’essai : dernier jour (${date}).`
      : `Version d’essai jusqu’au ${date} : encore ${days} jours.`,
} as const;
