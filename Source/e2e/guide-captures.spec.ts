import { randomUUID } from 'node:crypto';
import { join } from 'node:path';

import { expect, test, type Browser, type Page } from '@playwright/test';

import { DEMO_PASSWORDS } from '../apps/api/prisma/seed/data.js';
import { accountsLabels } from '../apps/web/src/labels-accounts.js';
import { adminLabels } from '../apps/web/src/labels-admin.js';
import { deliveryLabels } from '../apps/web/src/labels-delivery.js';
import { registerLabels } from '../apps/web/src/labels-register.js';
import { settingsLabels } from '../apps/web/src/labels-settings.js';
import { stationsLabels } from '../apps/web/src/labels-stations.js';
import { PHONE, shot, TABLET } from './guide-shot.js';

// The user guide's pictures (apps/web/guide, T-107): one pass over every role on the demo seed.
// Run on demand only: GUIDE_CAPTURES=1 DATABASE_URL=… pnpm e2e guide-captures
test.skip(!process.env.GUIDE_CAPTURES, 'GUIDE_CAPTURES=1 pour régénérer les images du guide');
test.use({ actionTimeout: 10_000 });

const CUSTOMER = 'Rasoanaivo Hanta';

const failures: string[] = [];

/** A section that fails is reported, its page kept for diagnosis, and the others still run. */
async function section(name: string, page: Page, body: () => Promise<void>) {
  try {
    await body();
  } catch (failure) {
    failures.push(`${name}: ${String(failure).split('\n')[0]}`);
    await page.screenshot({ path: join('test-results', `echec-${name}.png`) }).catch(() => {});
  }
}

async function open(browser: Browser, viewport = TABLET): Promise<Page> {
  const deviceScaleFactor = viewport === PHONE ? 2 : 1;
  return (await browser.newContext({ viewport, deviceScaleFactor })).newPage();
}

async function signIn(browser: Browser, username: string, viewport = TABLET): Promise<Page> {
  const password =
    username === 'boss'
      ? DEMO_PASSWORDS.boss
      : username === 'admin'
        ? DEMO_PASSWORDS.admin
        : DEMO_PASSWORDS.shop;
  const page = await open(browser, viewport);
  await page.goto('/');
  await page.getByLabel('Identifiant').fill(username);
  await page.getByLabel('Mot de passe', { exact: true }).fill(password);
  await page.getByRole('button', { name: 'Se connecter' }).click();
  await expect(page.getByRole('button', { name: 'Se déconnecter' })).toBeVisible();
  return page;
}

const band = (page: Page) => page.getByRole('contentinfo').getByRole('status');
const region = (page: Page, name: string) => page.getByRole('region', { name, exact: true });
const button = (page: Page, name: string | RegExp) =>
  page.getByRole('button', typeof name === 'string' ? { name, exact: true } : { name });

async function addLine(page: Page, entry: string, unit: RegExp) {
  await page.getByRole('searchbox', { name: 'Rechercher un article' }).fill(entry);
  await button(page, unit).first().click();
}

const tab = (page: Page, name: keyof typeof adminLabels.tabs) =>
  page.getByRole('tab', { name: adminLabels.tabs[name], exact: true }).click();

/** A panel by its title: the section (or block) around its heading. */
const panel = (page: Page, title: string) =>
  page
    .getByRole('heading', { name: title, exact: true, level: 2 })
    .locator('xpath=ancestor::*[self::section or self::div][1]');

test('images du guide', async ({ browser }) => {
  test.setTimeout(900_000);

  const login = await open(browser);
  await section('connexion', login, async () => {
    await login.goto('/');
    await login.getByLabel('Identifiant').fill('vola');
    await login.getByLabel('Mot de passe', { exact: true }).fill('xxxxxxxx');
    await shot(login, 'connexion', {
      of: login.locator('form').locator('..'),
      marks: [
        login.getByLabel('Identifiant'),
        login.getByLabel('Mot de passe', { exact: true }),
        button(login, 'Se connecter'),
      ],
    });
    await login.context().close();
  });

  // The very first opening (H95): the seed already has an admin with a password, only the state is played.
  const opening = await open(browser);
  await section('admin', opening, async () => {
    await opening.route('**/api/v1/auth/first-password', (route) =>
      route.fulfill({ json: { state: 'here' } }),
    );
    await opening.goto('/');
    const password = opening.getByLabel('Choisissez un mot de passe');
    const repeat = opening.getByLabel('Retapez le même mot de passe');
    await password.fill('xxxxxxxxxxxx');
    await repeat.fill('xxxxxxxxxxxx');
    await shot(opening, 'admin-mot-de-passe', {
      of: opening.locator('form').locator('..'),
      marks: [password, repeat, button(opening, 'Créer mon mot de passe')],
    });
    await opening.context().close();
  });

  // The admin first: the public display on, so that the calls show on it.
  const admin = await signIn(browser, 'admin');
  await section('admin', admin, async () => {
    await shot(admin, 'admin-premiers-pas', {
      of: region(admin, adminLabels.start.title),
    });
    await tab(admin, 'devices');
    const stations = region(admin, stationsLabels.title);
    // Saved first, then shown checked: click, and wait for it.
    await stations.getByLabel('Actif : Écran public').click();
    await expect(stations.getByLabel('Actif : Écran public')).toBeChecked();
    await stations.getByLabel(stationsLabels.name, { exact: true }).fill('Borne entrée');
    await stations.getByLabel('Type').selectOption({ label: 'Borne libre-service' });
    await stations.getByRole('button', { name: 'Ajouter le poste' }).click();
    await expect(stations.getByRole('link', { name: 'Adresse de la borne' })).toBeVisible();
    await shot(admin, 'admin-postes', { of: stations });
    const settings = region(admin, settingsLabels.parts.devices.title);
    await settings.getByLabel('Écran public allumé').click();
    await expect(settings.getByLabel('Écran public allumé')).toBeChecked();
    await settings.getByRole('button', { name: 'Enregistrer' }).click();
    await admin.waitForTimeout(800);
    await tab(admin, 'store');
    await shot(admin, 'admin-parametres', {
      of: region(admin, settingsLabels.parts.store.title),
      maxHeight: 620,
    });
  });
  await section('admin-comptes', admin, async () => {
    await tab(admin, 'accounts');
    const accounts = region(admin, 'Comptes');
    await shot(admin, 'admin-comptes', { of: accounts, maxHeight: 560 });
    await accounts.getByRole('button', { name: accountsLabels.add }).click();
    await accounts.getByLabel(accountsLabels.username).fill('miora');
    await accounts.getByLabel(accountsLabels.fullName).fill('Miora Rakoto');
    const role = accounts.getByRole('checkbox', { name: 'Caissier' });
    await role.check();
    const create = accounts.getByRole('button', { name: accountsLabels.create });
    await shot(admin, 'admin-1-compte', {
      of: accounts,
      maxHeight: 640,
      marks: [
        accounts.getByLabel(accountsLabels.username),
        accounts.getByLabel(accountsLabels.fullName),
        accounts.getByRole('group', { name: accountsLabels.roles }),
        create,
      ],
    });
    await create.click();
    await expect(band(admin)).toContainText('créé');
    if (!(await accounts.getByLabel(accountsLabels.secrets.password).isVisible()))
      await accounts
        .getByRole('row', { name: /miora/ })
        .getByRole('button', { name: accountsLabels.editGo })
        .click();
    const password = accounts.getByLabel(accountsLabels.secrets.password);
    const given = randomUUID();
    await password.fill(given);
    const set = accounts.getByRole('button', { name: accountsLabels.secrets.setPassword });
    await shot(admin, 'admin-2-mot-de-passe', {
      of: accounts.getByText(accountsLabels.secrets.title('Miora Rakoto')).locator('../..'),
      marks: [password, set],
    });
    await set.click();
    await expect(band(admin)).toContainText('défini');

    // The same person's first time: the password they were given only serves to come in.
    const first = await open(browser);
    await first.goto('/');
    await first.getByLabel('Identifiant').fill('miora');
    await first.getByLabel('Mot de passe', { exact: true }).fill(given);
    await button(first, 'Se connecter').click();
    const chosen = first.getByLabel('Votre nouveau mot de passe');
    await chosen.fill(randomUUID().slice(0, 12));
    await shot(first, 'connexion-nouveau', {
      of: first.locator('form').locator('..'),
      marks: [chosen, first.locator('form button[type=submit]')],
    });
    await first.context().close();
  });

  // The salesperson: customer, lines, quote, order.
  const sales = await signIn(browser, 'vola');
  const search = sales.getByRole('searchbox', { name: 'Rechercher un article' });
  let ticket = '';
  await section('commercial', sales, async () => {
    await shot(sales, 'bandeau', {
      of: sales.getByRole('banner'),
      plain: true,
      marks: [button(sales, 'Guide'), button(sales, 'Se déconnecter')],
    });
    const choose = button(sales, 'Choisir le client');
    await shot(sales, 'vente-1-ecran', { maxHeight: 330, marks: [choose] });
    await choose.click();
    const customers = sales.getByRole('dialog', { name: 'Client du devis' });
    await customers.getByLabel('Téléphone ou nom du client').fill('Rasoa');
    const found = customers.getByRole('button', { name: CUSTOMER });
    await expect(found).toBeVisible();
    await shot(sales, 'vente-1-client', {
      of: customers,
      marks: [customers.getByLabel('Téléphone ou nom du client').locator('..'), found],
    });
    await found.click();

    await search.fill('savon');
    const unit = button(sales, /^paquet/).first();
    await expect(unit).toBeVisible();
    const piece = button(sales, /^pièce/).first();
    await sales.waitForTimeout(400);
    await shot(sales, 'vente-2-article', { maxHeight: 330, marks: [search.locator('..'), piece] });
    await search.fill('2*SAV-001');
    await expect(unit).toBeVisible();
    await unit.click();
    await addLine(sales, 'RIZ-001', /^sac 25 kg/);
    await addLine(sales, '3*HUI-001', /^bouteille/);
    await expect(sales.getByRole('table')).toContainText('HUI-001');
    const quantity = button(sales, /^Quantité de la ligne 1/);
    const order = button(sales, 'Valider la commande');
    await shot(sales, 'vente-3-devis', { marks: [quantity, order] });

    await quantity.click();
    await expect(region(sales, 'Ligne 1')).toBeVisible();
    await shot(sales, 'vente-ligne', { of: region(sales, 'Ligne 1') });
    await region(sales, 'Ligne 1').getByRole('button', { name: 'Fermer' }).click();

    await button(sales, 'Enregistrer le devis').click();
    await expect(band(sales)).toContainText('enregistré');
    await shot(sales, 'vente-devis-enregistre', {
      marks: [sales.getByRole('link', { name: 'Ouvrir le PDF' })],
    });
    await order.click();
    const done = sales.getByRole('dialog', { name: 'Commande validée' });
    await expect(done).toBeVisible();
    ticket = /ticket (\S+) —/.exec((await band(sales).textContent()) ?? '')?.[1] ?? '';
    const next = button(sales, 'Nouveau devis');
    await shot(sales, 'vente-4-ticket', { of: done, marks: [next] });
    await next.click();
  });

  // A second order, left waiting at the register, from the same salesperson.
  await section('commercial-2', sales, async () => {
    await button(sales, 'Choisir le client').click();
    const customers = sales.getByRole('dialog', { name: 'Client du devis' });
    await customers.getByLabel('Téléphone ou nom du client').fill('Tsara');
    await customers.getByRole('button', { name: 'Épicerie Tsara Be' }).click();
    await addLine(sales, '10*SUC-001', /^kg/);
    await addLine(sales, '2*EAU-001', /^pack de 6/);
    await button(sales, 'Valider la commande').click();
    await expect(sales.getByRole('dialog', { name: 'Commande validée' })).toBeVisible();
    await button(sales, 'Nouveau devis').click();
    await button(sales, 'Mes devis et commandes').click();
    await sales.waitForTimeout(600);
    await shot(sales, 'vente-mes-commandes', { of: sales.getByRole('dialog').first() });
  });

  // The cashier: open, call, control, discount asked to the owner.
  const register = await signIn(browser, 'caisse1');
  await section('caisse', register, async () => {
    const opening = region(register, registerLabels.openTitle);
    const till = opening.getByRole('button', { name: 'Caisse 1' });
    await till.click();
    const float = opening.getByLabel(registerLabels.openingFloat);
    await float.fill('50 000');
    const openTill = opening.getByRole('button', { name: registerLabels.openRegister });
    await shot(register, 'caisse-1-ouvrir', { of: opening, marks: [till, float, openTill] });
    await openTill.click();
    await expect(button(register, registerLabels.call(ticket))).toBeVisible();
    await shot(register, 'caisse-2-file', {
      maxHeight: 400,
      marks: [button(register, registerLabels.callNext)],
    });
    await button(register, registerLabels.call(ticket)).click();
    const pay = button(register, registerLabels.pay);
    await expect(pay).toBeVisible();
    await shot(register, 'caisse-3-controle', { maxHeight: 620, marks: [pay] });

    await button(register, registerLabels.totalDiscount).click();
    const discount = register.getByRole('dialog', { name: registerLabels.totalDiscount });
    await expect(discount).toBeVisible();
    await shot(register, 'caisse-remise', { of: discount });
    await discount.getByRole('button', { name: 'Fermer' }).first().click();

    const askOwner = button(register, 'Demander au boss');
    await askOwner.click();
    const ask = register.getByRole('dialog', { name: 'Demander une remise au boss' });
    const asked = ask.getByLabel('Remise demandée, total');
    await asked.fill('10');
    await ask.getByLabel('Motif').selectOption({ index: 1 });
    const send = ask.getByRole('button', { name: 'Envoyer au boss' });
    await shot(register, 'caisse-demande-boss', {
      of: ask,
      marks: [asked, ask.getByLabel('Motif'), send],
    });
    await send.click();
    await expect(band(register)).toContainText('Demande envoyée');
  });

  // The owner answers the request, on a phone.
  const owner = await signIn(browser, 'boss', PHONE);
  await section('boss-demande', owner, async () => {
    const requests = region(owner, 'Demandes de remise');
    const grant = requests.getByRole('button', { name: 'Accorder' }).first();
    await expect(grant).toBeVisible();
    await shot(owner, 'boss-1-demande', {
      of: requests.getByRole('article').first(),
      marks: [grant],
    });
    await grant.click();
    await expect(band(owner)).toContainText('Remise accordée');
  });

  // Back at the register: the discount applied, the payment, the invoice.
  await section('caisse-paiement', register, async () => {
    await expect(band(register)).toContainText('accordé');
    await button(register, registerLabels.pay).click();
    const payment = register.getByRole('dialog', {
      name: registerLabels.payTitle(ticket, CUSTOMER),
    });
    const method = payment.getByLabel(registerLabels.method).first();
    const received = payment.getByLabel(registerLabels.cashReceived);
    await received.fill('250 000');
    const cashIn = payment.getByRole('button', { name: /^Encaisser .*MGA$/ });
    await shot(register, 'caisse-4-paiement', { of: payment, marks: [method, received, cashIn] });
    await received.fill('');
    await payment.getByLabel(registerLabels.lineAmount, { exact: true }).first().fill('100 000');
    await payment.getByRole('button', { name: registerLabels.addMethod }).click();
    await payment.getByLabel(registerLabels.reference).fill('MP-240611-0042');
    await shot(register, 'caisse-deux-moyens', { of: payment });
    await cashIn.click();
    const invoice = register.getByRole('link', { name: registerLabels.openInvoice });
    await expect(invoice).toBeVisible();
    await shot(register, 'caisse-5-facture', { maxHeight: 420, marks: [invoice] });
  });

  // The warehouse: take, prepare, call, hand over.
  // A lower screen: the list and the button that follows it fit one picture without a gap.
  const counter = await signIn(browser, 'magasin1', { width: 1280, height: 560 });
  await section('livraison', counter, async () => {
    await expect(button(counter, deliveryLabels.take(ticket))).toBeVisible();
    await shot(counter, 'livraison-1-file', {
      maxHeight: 400,
      marks: [button(counter, deliveryLabels.takeNext)],
    });
    await button(counter, deliveryLabels.take(ticket)).click();
    const ready = button(counter, deliveryLabels.ready);
    await expect(ready).toBeVisible();
    await shot(counter, 'livraison-2-preparer', { marks: [ready] });
    await ready.click();
    const boxes = [1, 2, 3].map((position) =>
      counter.getByRole('checkbox', { name: deliveryLabels.handed(position) }),
    );
    for (const box of boxes) await box.check();
    const deliver = button(counter, deliveryLabels.deliver);
    await shot(counter, 'livraison-3-remettre', { marks: [boxes[0]!, deliver] });
    await deliver.click();
    await expect(band(counter)).toContainText('livré');
  });

  // The public display, after the calls of the register and the counter.
  await section('ecran', register, async () => {
    const display = await open(browser);
    await display.goto('/ecran/DEMO-ECRAN');
    await display.waitForTimeout(1000);
    await button(register, registerLabels.callNext).click();
    await display.waitForTimeout(1500);
    await shot(display, 'ecran-public', { maxHeight: 460 });
    await display.context().close();
    // Back in the queue: the register is free again, to be closed.
    await button(register, registerLabels.noShow).click();
    await expect(button(register, 'Clôturer la caisse')).toBeVisible();
  });

  await section('borne', admin, async () => {
    await tab(admin, 'devices');
    const link = region(admin, stationsLabels.title).getByRole('link', {
      name: 'Adresse de la borne',
    });
    const href = await link.getAttribute('href');
    const kiosk = await open(browser);
    await kiosk.goto(href!);
    await kiosk.waitForTimeout(1500);
    await shot(kiosk, 'borne', { maxHeight: 640 });
    await kiosk.context().close();
  });

  // The cashier closes the register.
  await section('caisse-cloture', register, async () => {
    await button(register, 'Clôturer la caisse').click();
    const closing = register.getByRole('dialog');
    await expect(closing.getByText('Espèces attendues dans le tiroir')).toBeVisible();
    const counted = closing.getByLabel('Espèces comptées (MGA)');
    await counted.fill('150 000');
    await shot(register, 'caisse-6-cloture', {
      of: closing,
      marks: [counted, closing.getByRole('button', { name: 'Clôturer définitivement' })],
    });
  });

  const manager = await signIn(browser, 'responsable');
  await section('responsable', manager, async () => {
    await manager.waitForTimeout(800);
    await shot(manager, 'responsable-1-files');
    for (const [title, name] of [
      ['Articles sous le seuil d’alerte', 'responsable-stock'],
      ['Articles', 'responsable-articles'],
      ['Import Excel des articles', 'responsable-import'],
      ['Journal d’audit', 'responsable-journal'],
    ] as const)
      await shot(manager, name, { of: panel(manager, title), maxHeight: 620 });
  });

  await section('boss', owner, async () => {
    await owner.reload();
    await expect(panel(owner, 'Chiffres des ventes')).toBeVisible();
    await owner.waitForTimeout(800);
    for (const [title, name] of [
      ['Chiffres des ventes', 'boss-2-chiffres'],
      ['Plafonds de remise', 'boss-plafonds'],
      ['Codes promo', 'boss-codes'],
    ] as const)
      await shot(owner, name, { of: panel(owner, title), maxHeight: 900 });
  });

  expect(failures, failures.join('\n')).toEqual([]);
});
