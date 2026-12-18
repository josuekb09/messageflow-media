# Rapport final — MessageFlow 1.0.13 (nuit du 17 au 18 décembre 2026)

## Phases

| Phase | Contenu | Commit | Résultat |
|---|---|---|---|
| F1 | Un seul logo partout | d72ffda | Terminé, vu sur photo, aussi dans l'installateur |
| F2 | Chercher une phrase dans un livre ou un chapitre de la Bible | 1018d28 | Terminé, 8 contrôles par langue bons |
| F3 | Coches ✓ + heure, « Déjà projeté » repliable avec poignée | db4e0e0 | Terminé |
| F4 | Vidéos fluides (copie facile automatique, fondu, journal) | 7865c18 | Terminé, 0 % d'images perdues après copie |
| F5 | Éditeur de chants de l'église, base à part, .mfsong | c2777c7 | Terminé, rien de caché |
| F6 | Stabilité : contrôle au démarrage, projecteur, reprise après plantage, favoris gardés, copies, F1 | 32db66d | Terminé |
| F7 | Non-régression EN/FR/SW, installateur de test | e772d18 | Terminé |
| Final | Test de mise à jour, notes, fusion, étiquette, brouillon | ca5d616, c139823, d95d466 | Terminé |

## Vérifié

- **dotnet test : 483 sur 483** (dernier passage complet à 1 h 54 ; ensuite seul le test d'étape de l'installateur a changé : 14 sur 14 rejoués).
- **Base** : la base de l'installateur est identique à la référence (SHA-256 `75afe0b289e13eec673d483e1614cc951bd85f938d0c71f989984669f196a76a`, inchangée) ; integrity_check « ok » ; les 2 index plein texte « ok ». Aussi contrôlé dans la version installée.
- **Vraie fenêtre, EN, FR et SW** :
  - Parcours principal (prédications, Bible, recherche dans un livre, chants et recueil, Déjà projeté, favoris, historique, page libre, vidéo) : 103 bons sur 104 dans chaque langue.
  - Éditeur de chants de l'église et Réglages : tout bon dans les 3 langues (passage final de 2 h 09).
  - Code PIN et administration : bons dans les 3 langues en F6, code inchangé depuis.
  - F1, copies et reprise après plantage : bons en F6.
- **Installateur de test** installé, ouvert en 3 s sans erreur, désinstallé.
- **Mise à jour réelle 1.0.12 → 1.0.13** (vrais installateurs, `tools\Installer\test-update-keeps-songs.ps1`) :
  - L'ancienne bibliothèque est mise de côté, puis reprise au premier démarrage (« Favourites and history brought back: 2 of 2 »).
  - Après la mise à jour, toujours là : le chant de l'église, le paragraphe favori, le verset favori (Jean 3:16) et un réglage.
  - Après la désinstallation, le chant est encore là. Le témoin a ensuite été nettoyé.
- **Version 1.0.13 partout** : programme, `app.manifest` (disait 1.0.8.0), les deux scripts d'installation. Le programme installé dit 1.0.13.

- **Correction plein écran (18 décembre, matin)** :
  - Les chants remplissent l'écran : marges de 3 %, au plus une ligne par sixième de la hauteur, lignes du chant gardées.
  - En mode fenêtre, la mise en page se fait sur la zone visible : la dernière ligne n'est plus coupée.
  - Galerie de 31 images dans `docs\projection-fill\` (1920x1080, 1366x768, 1280x1024, 150 %, fenêtre, aperçu de l'éditeur) : rien de coupé, tous les chants touchent la largeur ou la hauteur. Avant la correction, le paragraphe 118 de 63-0317E en kiswahili était coupé de 29 px en mode fenêtre.
- **Nouveau culte (tâche A)** :
  - La liste « Déjà projeté » et les ✓ repartent à vide un autre jour, après 4 h sans projection, ou avec « Nouveau culte » (question, puis « Annuler » 10 s).
  - Les lignes étoilées restent ; l'historique n'est jamais vidé.
  - Vérifié dans la vraie fenêtre en EN, FR et SW : Non garde la liste, Oui la vide, Annuler la remet, Annuler disparaît après 10 s.
- dotnet test : **506 sur 506** après ces deux changements.

## PAS vérifié

- **Un vrai projecteur ou une télé** : un seul écran ici. C'est ton test.
- **Favoris > « Projeter »** : l'outil ne peut pas appuyer dessus (Windows le dit « hors écran »), alors que le bouton est visible sur la capture. À voir absolument à la télé, dans les 3 langues.
- **Une vraie vidéo d'iPhone** : seulement des fichiers équivalents fabriqués.
- **Reprise après plantage en FR** : vue correcte sur la capture, mais l'outil n'a pas pu lire le message dans ses 3 passages.
- Installation sur un autre PC que celui-ci.

## Caché ou retiré

- Rien n'est caché derrière un réglage : l'éditeur de chants est livré complet.
- Retirés plus tôt : « Nettoyage avancé » de l'administration, F11 sur le projecteur.

## Limites connues

- Une vidéo lourde projetée avant la fin de sa copie facile peut encore saccader.
- Tonalités des cantiques 66 et 90 vides.
- Pas de fenêtre « À propos ».

## Installateurs

- **Final** : `E:\MessageFlow Releases\1.0.13\MessageFlowMediaSetup.exe`
  - **696 956 406 octets**
  - SHA-256 **`D3C8FADD919F7F136576D9D9CB35F0A15F110501C5EDF4ED6C75C780790AF4B8`**
  - Il s'installe comme « MessageFlow Media » et remplace la version de l'église.
- **Test** : `E:\MessageFlow Releases\1.0.13-beta\MessageFlowMediaSetup.exe`
  - 696 956 430 octets
  - SHA-256 `59189B2084B28608E332CAF1D0E1C5D4C2B11E39D35FC90354ED18EF5CE86496`
  - Installé, ouvert en 4 s sans erreur, désinstallé.
  - Il s'installe comme « MessageFlow TEST », à côté de la version de l'église.

## GitHub

- `fix/1.0.13` fusionné dans `main` (d95d466), étiquette **v1.0.13**, code et étiquette envoyés.
- Release **v1.0.13 en BROUILLON** (pas publiée), avec les notes `docs\RELEASE_NOTES_1.0.13.md`. 1.0.12 reste « Latest ».
- **Installateur sur le brouillon : OUI** (remplacé le 18 décembre à 7 h 33, après le plein écran et le nouveau culte). 696 956 406 octets ; GitHub donne le même SHA-256 (`d3c8fadd…790af4b8`). L'étiquette v1.0.13 pointe sur la fusion 751c777.
- Site : branche `site-1.0.13` envoyée (taille et SHA-256 du nouvel installateur), aperçu Vercel https://messageflow-media-4byr5kyvo-josue-kabuya-s-projects.vercel.app. **Non fusionnée** : à fusionner après le clic sur Publish.
- Pas touché : la branche du site (`release-site-1.0.13`, non fusionnée), aucun courriel ni annonce, le flux de mise à jour des églises.

## Ce matin (10 lignes)

1. Installer `E:\MessageFlow Releases\1.0.13-beta\MessageFlowMediaSetup.exe` (MessageFlow TEST) sur le PC de la télé.
2. Suivre `docs\TEST_TV_1.0.13.md`, parties 0 à 8 (environ 30 min).
3. À voir absolument : pas d'écran noir après « Tester l'écran », Favoris > Projeter en FR/EN/SW, vidéo iPhone, lisible au fond.
4. Créer un chant de l'église, relancer l'installateur de test par-dessus : le chant doit rester.
5. Si un point ne va pas : ne pas publier, m'envoyer le point et `logs\app-startup.log`.
6. Si tout va bien : désinstaller MessageFlow TEST (Paramètres > Applications).
7. GitHub > Releases > brouillon « MessageFlow Media 1.0.13 » : `MessageFlowMediaSetup.exe` est déjà joint ; relire les notes.
8. Comparer son SHA-256 avec `D3C8FADD…790AF4B8` (fichier `SHA256.txt` du même dossier).
9. Cliquer **Publish release**.
10. Ensuite seulement : fusionner le site, mettre à jour le flux, annoncer aux églises.

Note : une mise à jour de gstack est disponible (1.99.5.0 → 1.112.1.0), à faire quand tu veux avec `/gstack-upgrade`.

TOUT EST PRÊT — IL NE RESTE QUE TON TEST TÉLÉ ET LE CLIC SUR PUBLISH 🏆
