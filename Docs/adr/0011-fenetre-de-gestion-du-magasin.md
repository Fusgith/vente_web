# ADR-0011 — Une fenêtre de gestion (.exe) au lieu des scripts à double-cliquer

Date : 16/12/2026 · Statut : **Accepté** — exigence de l'utilisateur du 14/12/2026 (« jamais de terminal », « toujours une fenêtre de gestion et de lancement », « de préférence, fournir les dépendances ») rappelée le 16/12/2026. Remplace, dans l'ADR-0007, la phrase sur les scripts à double-cliquer ; le reste de l'ADR-0007 tient.

## Contexte
Le dossier livré contenait trois `.cmd` qui ouvraient une fenêtre noire et posaient leurs questions au clavier. Rien ne disait, avant d'installer, s'il manquait quelque chose au PC. Et il manquait quelque chose : PostgreSQL et le module des mots de passe (argon2) demandent la bibliothèque Visual C++ de Microsoft, absente d'un Windows neuf.

## Décision
- **Un seul programme à ouvrir** : `Gestion du magasin.exe`, à la racine du dossier. Il ouvre et arrête l'application, installe et met à jour, vérifie le PC, sauvegarde et restaure, ouvre le guide. Plus aucun `.cmd` ni `.bat` dans le projet.
- **C# et Windows Forms**, compilés par le `csc` du .NET Framework 4.8 présent dans tout Windows 10 et 11 : rien à installer, ni pour construire ni pour l'ouvrir. Même cadre que l'atelier (T-103) : `Source/tools/atelier` pour les fichiers communs, `Source/tools/magasin` pour ceux du magasin, `Source/scripts/fenetre-magasin.mjs` pour la compilation, lancée par `dist.mjs`.
- **Le travail reste dans les scripts PowerShell** (`installer`, `services`, `sauvegarder`, `restaurer`), lancés sans fenêtre. Ils reçoivent leurs réponses par l'environnement et rendent leur avancement ligne par ligne.
- **Vérification à chaque ouverture** : Windows, emplacement du dossier, programmes fournis (essayés pour de vrai), place, ports, adresse du serveur, disque externe, services, dernière sauvegarde. Un manque donne ce qu'il faut faire et, s'il y a quelque chose à télécharger, le bouton vers la page. L'installation est refusée tant qu'un problème bloquant reste.
- **La bibliothèque Visual C++ est livrée** à côté des programmes qui la demandent (`vcruntime140.dll`, `vcruntime140_1.dll`, `msvcp140.dll`, copiées du PC qui construit ; Microsoft prévoit ce déploiement à côté du programme).

## Conséquences
- La fenêtre demande les droits d'administrateur à chaque ouverture : services, base et paramètres du magasin sont protégés.
- Le `.exe` n'est pas signé : Windows écrit « Éditeur inconnu », et SmartScreen peut demander « Informations complémentaires », puis « Exécuter quand même ». Un certificat de signature est payant ; à décider avant une vente large.
- Les mots de passe affichés une seule fois (admin, coffre) passent par la sortie du script vers la fenêtre, jamais par un fichier ni par le journal.
- Tâche : T-104.
