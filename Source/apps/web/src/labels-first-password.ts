/** The very first opening: the admin the installation created chooses their password (H95). */
export const firstPasswordLabels = {
  title: 'Créer le mot de passe de l’administrateur',
  instruction: 'Première ouverture : choisissez le mot de passe de l’administrateur.',
  help: 'C’est le compte qui crée tous les autres. Notez ce mot de passe : personne d’autre ne le connaît et l’application ne peut pas vous le redonner.',
  username: 'Votre identifiant',
  password: 'Choisissez un mot de passe',
  passwordHint: (min: number) => `${min} caractères au moins.`,
  repeat: 'Retapez le même mot de passe',
  different: 'Les deux mots de passe ne sont pas identiques.',
  submit: 'Créer mon mot de passe',
  submitting: 'Enregistrement…',
  /** Another device of the shop: the password is not chosen there. */
  elsewhere:
    'Première ouverture : l’administrateur doit d’abord créer son mot de passe. Cela se fait sur le PC serveur, là où l’application a été installée. Ouvrez-la sur ce PC, puis revenez ici.',
};
