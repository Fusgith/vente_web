import type { StationType } from '@vente-web/shared';

const PAIRED_FOR: Record<StationType, string> = {
  SALES: 'Il ne servira plus qu’aux commerciaux, au responsable, à l’admin et au boss.',
  REGISTER: 'Il ne servira plus qu’aux caissiers, au responsable, à l’admin et au boss.',
  DELIVERY: 'Il ne servira plus qu’aux magasiniers, au responsable, à l’admin et au boss.',
  DISPLAY: '',
  KIOSK: '',
};

/** The shop's stations and the pairing of devices (T-015, RG-USR-09, H71); `labels.stations`. */
export const stationsLabels = {
  title: 'Appareils du magasin',
  /** The confusion of a first opening (H94): a person is not a device. */
  difference:
    'Un compte est une personne ; un poste est un appareil. Exemple : Rasoa a un compte «\u00a0commercial\u00a0», et la tablette qu’elle utilise est le poste «\u00a0Tablette 1\u00a0».',
  help: 'Cette page est facultative, sauf pour l’écran public et la borne : sans aucun appareil appairé, chacun se connecte depuis n’importe quel appareil. Dès que vous en appairez un, chaque appareil doit être appairé pour qu’on y travaille ; seuls l’admin et le boss se connectent encore partout.',
  howTo:
    'Pour réserver un appareil : ajoutez un poste, puis, depuis l’appareil lui-même, connectez-vous en admin et touchez «\u00a0Appairer cet appareil\u00a0».',
  types: {
    SALES: 'Tablette commerciale',
    REGISTER: 'Caisse',
    DELIVERY: 'Comptoir de livraison',
    DISPLAY: 'Écran public',
    KIOSK: 'Borne libre-service',
  } satisfies Record<StationType, string>,
  /** Who may work on a paired device of this type (RG-USR-09). */
  typeHints: {
    SALES: 'seuls les commerciaux et le responsable pourront s’y connecter pour travailler.',
    REGISTER: 'seuls les caissiers et le responsable pourront s’y connecter pour travailler.',
    DELIVERY: 'seuls les magasiniers et le responsable pourront s’y connecter pour travailler.',
    DISPLAY:
      'la télévision qui appelle les numéros de ticket : aucun compte, elle s’ouvre par son adresse.',
    KIOSK:
      'la tablette où les clients composent leur panier seuls : aucun compte, elle s’ouvre par son adresse.',
  } satisfies Record<StationType, string>,
  type: 'Type',
  name: 'Nom de l’appareil',
  nameHint:
    'Le nom de l’appareil, pas celui d’une personne : «\u00a0Tablette 1\u00a0», «\u00a0Caisse 1\u00a0».',
  active: 'Actif',
  pairing: 'Appareil',
  add: 'Ajouter le poste',
  empty: 'Aucun poste déclaré.',
  pair: 'Appairer cet appareil',
  /** Pairing acts on the device in hand: its effect is said before, not discovered after. */
  confirm: (name: string, type: StationType) =>
    `Cet appareil deviendra «\u00a0${name}\u00a0». ${PAIRED_FOR[type]} Les appareils non appairés n’ouvriront plus que l’admin et le boss.`,
  confirmGo: 'Oui, appairer',
  cancel: 'Annuler',
  release: 'Décocher «\u00a0Actif\u00a0» libère l’appareil : il redevient utilisable par tous.',
  pairedOn: (date: string) => `Appairé le ${date}`,
  unpaired: 'Aucun appareil',
  /** The display opens at its address, on the TV's browser, with no account. */
  displayLink: 'Adresse de l’écran',
  kioskLink: 'Adresse de la borne',
  added: (name: string) => `Poste «\u00a0${name}\u00a0» ajouté.`,
  saved: (name: string) => `Poste «\u00a0${name}\u00a0» enregistré.`,
  paired: (name: string) => `Cet appareil est maintenant le poste «\u00a0${name}\u00a0».`,
  notKept:
    'Ce navigateur refuse de garder la clé (navigation privée ?) : l’appareil reste non appairé.',
};
