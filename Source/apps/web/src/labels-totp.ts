/** The boss's and the admin's own authenticator (T-112, RG-USR-04, H87): `labels.totp`. */
export const totpLabels = {
  title: 'Double authentification',
  off: 'Pour vous connecter hors du magasin, il faut aussi un code de votre téléphone. Installez sur votre téléphone une application d’authentification (Google Authenticator ou Microsoft Authenticator, gratuites), puis associez-la ici. Cela se fait une seule fois, dans le magasin.',
  on: 'Active : hors du magasin, la connexion demande aussi le code de votre application d’authentification.',
  remoteOnly:
    'Pour l’activer ou changer de téléphone, connectez-vous depuis le magasin avec votre mot de passe.',
  start: 'Associer mon téléphone',
  restart: 'Changer de téléphone',
  starting: 'Préparation…',
  /** A new phone replaces the old one only with the old one's current code. */
  currentCode: 'Code actuel de votre ancien téléphone',
  stepLink:
    'Sur le téléphone qui a l’application : touchez le bouton ci-dessous, elle ajoute le compte toute seule.',
  link: 'Ajouter à mon application d’authentification',
  stepKey:
    'Sinon, dans l’application, choisissez « Saisir une clé de configuration » et tapez cette clé (type : basé sur l’heure) :',
  stepCode: 'Tapez enfin le code à 6 chiffres que l’application affiche pour ce compte :',
  code: 'Code à 6 chiffres',
  confirm: 'Valider',
  confirming: 'Validation…',
  cancel: 'Annuler',
  done: 'Double authentification activée.',
} as const;
