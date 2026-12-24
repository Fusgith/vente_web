/** The accounts, managed by the admin (T-016, annexe B, RG-USR-06); `labels.accounts`. */
export const accountsLabels = {
  title: 'Comptes',
  help: 'Un compte, c’est une personne : son identifiant, son mot de passe et ce qu’elle a le droit de faire. Un compte ne se supprime jamais : on le désactive.',
  add: 'Nouveau compte',
  edit: (name: string) => `Modifier le compte de ${name}`,
  editGo: 'Modifier',
  formNew: 'Nouveau compte',
  formEdit: (name: string) => `Compte de ${name}`,
  username: 'Identifiant',
  usernameHint: 'Sans espace : il se tape au clavier du poste.',
  fullName: 'Nom complet',
  fullNameHint: 'Le nom de la personne : il s’affiche à l’écran et s’imprime sur ses documents.',
  roles: 'Rôles',
  rolesHint:
    'Ce que la personne fait au magasin. Cochez-en plusieurs si elle fait plusieurs métiers.',
  ticketLetter: 'Lettre de ticket',
  /** RG-TKT-01, RG-USR-07: what the letter is for, with the letter typed as the example. */
  ticketLetterHint: (letter: string) =>
    `Elle commence le numéro des tickets remis à ses clients : ${letter}1, ${letter}2, ${letter}3… Le client attend l’appel de ce numéro, et la caisse voit quel commercial l’a servi. Chaque commercial a la sienne ; ce n’est ni un code ni un mot de passe.`,
  missing: (parts: string[]) => `Il manque : ${parts.join(', ')}.`,
  missingParts: {
    username: 'un identifiant (lettres et chiffres, sans espace)',
    fullName: 'le nom complet',
    roles: 'au moins un rôle',
    ticketLetter: 'la lettre de ticket',
  },
  active: 'Compte actif',
  closesSessions: 'Changer les rôles ou désactiver le compte ferme ses sessions ouvertes.',
  create: 'Créer le compte',
  save: 'Enregistrer',
  saving: 'Enregistrement…',
  cancel: 'Annuler',
  created: (name: string) => `Compte de ${name} créé.`,
  saved: (name: string) => `Compte de ${name} enregistré.`,
  list: 'Comptes du magasin',
  head: {
    username: 'Identifiant',
    fullName: 'Nom',
    roles: 'Rôles',
    letter: 'Lettre',
    state: 'État',
    access: 'Accès',
  },
  state: { active: 'Actif', inactive: 'Désactivé', locked: 'Verrouillé' },
  access: {
    password: 'Mot de passe',
    passwordToChange: 'Mot de passe à changer',
    totp: 'TOTP',
    none: 'Aucun',
  },
  /** Right after the creation: the account opens nothing until it has its way in. */
  next: (name: string) =>
    `Dernière étape : le compte de ${name} est créé, donnez-lui maintenant de quoi se connecter.`,
  finish: 'Terminer',
  /** The ways in of one account (T-016f): set or reset, never shown. */
  secrets: {
    title: (name: string) => `Accès de ${name}`,
    help: 'Vous fixez un mot de passe sans jamais voir l’ancien ; chaque changement ferme les sessions ouvertes avec lui.',
    password: 'Nouveau mot de passe',
    passwordHint: (min: number) =>
      `${min} caractères au moins ; la personne le remplacera à sa prochaine connexion.`,
    setPassword: 'Définir le mot de passe',
    passwordSet: (name: string) => `Mot de passe de ${name} défini.`,
    ownerHelp:
      'Le mot de passe du boss reste le sien : remettez-lui un code d’activation, il choisira son mot de passe avec.',
    issueCode: 'Créer un code d’activation',
    code: 'Code à remettre au boss',
    codeUntil: (date: string, time: string) => `Valable une fois, jusqu’au ${date} à ${time}.`,
    codeIssued: (name: string) => `Code d’activation de ${name} créé.`,
    unlock: 'Déverrouiller',
    unlocked: (name: string) => `Compte de ${name} déverrouillé.`,
    resetTotp: 'Effacer le TOTP',
    totpReset: (name: string) =>
      `TOTP de ${name} effacé : il l’enregistrera à nouveau depuis le magasin.`,
    closeSessions: 'Fermer ses sessions',
    sessionsClosed: (name: string) => `Sessions de ${name} fermées.`,
    working: 'Envoi…',
  },
};
