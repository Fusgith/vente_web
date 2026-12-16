/** The end of a trial version: lock screen and login notice (T-105, H82): `labels.trial`. */
export const trialLabels = {
  title: 'Version d’essai',
  dataKept: 'Les données du magasin restent sur le serveur, rien n’est effacé.',
  /** Why the application is locked, by the server's state, and what to do. */
  reasons: {
    ended: {
      title: 'La période d’essai est terminée.',
      todo: 'Pour continuer, demandez la version complète au fournisseur de l’application. Elle s’installe par-dessus celle-ci et reprend vos données.',
    },
    clock: {
      title: 'L’horloge du serveur retarde.',
      todo: 'Remettez la date et l’heure exactes sur le PC serveur.',
    },
  },
  retry: 'Réessayer',
  /** Login screen, the last days of a trial (H82). */
  endsOn: (date: string, days: number) =>
    days <= 1
      ? `Version d’essai : dernier jour (${date}).`
      : `Version d’essai jusqu’au ${date} : encore ${days} jours.`,
} as const;
