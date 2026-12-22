# Rapport final — MessageFlow Media 1.0.14 (22 décembre 2026)

Branche `fix/1.0.14`, 33 commits locaux, **rien d'envoyé**.
Aucune publication, aucun déploiement, aucun courriel.
La base principale n'est pas remplacée. Le détail de chaque phase est dans `docs/PROGRESS_1.0.14.md`.

## État au 22 décembre, après l'accord de Josué
- Les 20 numéros imprimés sont retirés du texte. Vérifiés à nouveau dans les PDF : 20 sur 20.
- Base principale remplacée par la bibliothèque corrigée, après validation :
  - nouvelle empreinte `CA9E23DE…` ;
  - sauvegarde 1.0.13 `75AFE0B2…` gardée ;
  - retour en arrière : `docs/DATABASE_REPLACEMENT_1.0.14.md`.
- Tests :
  - suite complète 559 sur 559 ;
  - projection des 11 sermons touchés : 11 136 mises en page, 0 défaut ;
  - vraie application en SW, EN et FR : 0 échec.
- **Installateur FINAL** : `E:\MessageFlow Releases\1.0.14\MessageFlowMediaSetup.exe`.
  - 707 976 466 octets ;
  - SHA-256 `035BD90DC79C22E7A51DD596C7667A8D002E31E5E2B472B468B5D628274A16C0` ;
  - version 1.0.14 ;
  - base livrée identique, en contenu, à la base principale.
- Aucun installateur TEST : à la demande de Josué.
- Reste à faire par Josué : l'essai personnel (`docs/TEST_FINAL_1.0.14.md`), y compris la télé et la mise à jour par-dessus une 1.0.13, puis sa décision de publier.
- Rien n'est envoyé, publié ni déployé.

## Correction du 22 décembre, après le premier essai de Josué
- **Texte coupé** : la dernière ligne de certains textes était coupée. Cause : l'application dessinait les lettres un peu plus larges qu'elle ne les mesurait. Corrigé partout (Bible, chants, prédications, chants d'église, pages libres).
  - Même contrôle dans la vraie fenêtre, avant : 733 défauts sur 41 668 mises en page. Après : **0 sur 42 228**.
- **Une page par verset et par partie de chant**, toujours. Seuls les longs paragraphes de prédication et les longues pages libres ont des pages.
- **Recherche dans une prédication** : exacte, et mots trouvés en bleu vif.
- Tests : 582 sur 582 (23 nouveaux). Vraie application en EN, FR et SW : 0 échec.
- A+ et A- aux limites (130 % et 70 %) : 35 712 mises en page dans la vraie fenêtre, 0 défaut. A+ ne coupe plus en pages un paragraphe qui tient sur un écran.
- **Nouvel installateur FINAL** : même dossier, 707 990 385 octets, SHA-256 `85504FA3CD9D45F7B4D3087E2D607129D5E49B80FC7D9289627E2597FA600ECE`.
  - Il remplace celui de l'empreinte `035BD90D…`, gardé dans `E:\MessageFlow Releases\1.0.14-rollback-035BD90D`.
- La base n'a pas changé.

## 1. Phases du sprint
| Phase | État |
|---|---|
| S1 État actuel | Terminée |
| S2 Fidélité aux sources | Terminée (simulation seulement ; le retrait des 20 numéros attend Josué) |
| S3 Base et bibliothèque | Terminée (copie expérimentale ; remplacement en attente) |
| S4 Numéros imprimés | Terminée |
| S5 Qualité de la projection | Terminée |
| S6 Recherche et performance | Terminée |
| S7 Non-régression | Terminée (2 défauts corrigés, 1 point d'essai expliqué) |
| S8 Trois langues | Terminée |
| S9 Krefeld et site | Terminée (site non déployé) |
| S10 Deux écrans réels | **En attente** : un seul écran branché |
| S11 Tests et installateurs | Tests terminés ; **installateurs en attente** de l'accord sur la base |
| S12 Préparation de la publication | Terminée (ce rapport, notes de version, listes de contrôle) |

## 2. Tests
- Suite complète au commit `c0bdb75` : **551 réussis, 0 échoué, 0 ignoré**, sur la copie expérimentale. Recherche biblique sous 300 ms : réussie.
- Changement après cette suite :
  - commit `91c8c74` : texte d'un test remplacé par des mots inventés ;
  - fichier de test relancé : 32 sur 32.
- Vraie application, 26 contrôles par langue plus 8 vidéos, en SW, EN et FR :
  - premier passage : 0 plantage, 5 échecs, dont 2 vrais défauts, corrigés (`f4b72e2`, `1f98ccb`) ;
  - second passage, ciblé : 0 plantage, 1 échec.
- Cet échec : la pause de la vidéo de 200 Mo, en EN seulement. L'aperçu a été remplacé par sa copie légère pendant l'essai. La projection n'est pas concernée (voir PROGRESS, S7).
- Limite de 3 essais par langue dans la vraie application : atteinte en EN, FR et SW.

## 3. Bibliothèque
- 92 987 textes à trois tailles d'écran (243 933 mises en page) : 0 mot coupé, 0 débordement, 0 texte changé.
- Les 9 textes sous la taille minimale sur un écran 1024×768 sont réglés :
  - 8 par les corrections de la copie ;
  - 1 par la correction des guillemets »mot« (3 522 textes recontrôlés).
- Paragraphes corrigés : 11 021, à trois tailles d'écran, 0 défaut.
- Images d'essai : 5 résolutions (jusqu'à 3840×2160), à 100 % et 150 %.

## 4. Base de données (copie expérimentale, SHA-256 `95CEE575…`)
- Intégrité ok, clés étrangères 0 problème, deux index de recherche ok.
- 3 138 sermons (+45), 547 988 paragraphes (+8 752). Versets, chants et sections : identiques.
- Aucun identifiant ancien perdu.
- Base principale `75AFE0B2…` et sa sauvegarde : identiques, intactes.
- Remplacement et retour en arrière : `docs/DATABASE_REPLACEMENT_1.0.14.md`.

## 5. Fidélité aux sources
- 11 021 paragraphes corrigés (11 795 endroits), chacun avec sa page de PDF :

  | Catégorie | Paragraphes |
  |---|---|
  | A. En-têtes de page | 302 |
  | B. Mots collés | 37 |
  | C. Espace devant un signe | 59 |
  | D. Traits d'union perdus | 10 607 |
  | C et D ensemble | 2 |
  | E. Fin du titre | 14 |

  2 100 cas incertains laissés tels quels. Comparaison complète : dossier privé `audit-1.0.14`.
- Numéros imprimés : 53 sermons. Les 17 cas difficiles ont été vus sur le PDF ; aucun numéro deviné.
- 20 numéros imprimés restés dans le texte (19 paragraphes) : tous vus dans la marge du PDF. Simulation : 20 numéros et 20 espaces retirés, rien d'autre. **Pas appliqué.**
- Laissés dehors : le PDF anglais de Krefeld du 3 mars 1991, le chant « Here Is Love ». Les 3 sermons en double sont gardés.

## 6. Écrans physiques
- Un seul écran ce matin. Fait le 21 décembre sur un vrai second écran : voir PROGRESS.
- **À faire** : Frère Frank en anglais, Bible en kiswahili. Liste d'essai : `docs/TEST_TV_1.0.14.md`.

## 7. Installateurs
- Pas construits : ils attendent l'accord sur la base. Commandes exactes : PROGRESS, S11.
- Cibles :
  - `E:\MessageFlow Releases\1.0.14-beta\MessageFlowMediaSetup-TEST.exe` ;
  - `E:\MessageFlow Releases\1.0.14\MessageFlowMediaSetup.exe`.

## 8. Commits du sprint (22 décembre)
- Corrections :
  - `f4b72e2` : clavier après le choix d'un numéro imprimé ;
  - `1f98ccb` : fichier d'une page libre selon son type ;
  - `91c8c74` : plus d'extrait de sermon dans un test.
- Notes : `83b527d` (S1), `423b32c` (S2), `1e17f78` (S3), `8cbecbf` (S4), `2e97f33` (S5), `1d15079` (S6), `7b28691` (S7-S8), `2f95df6` (S9), `52e2e12` (S10), `c0bdb75` (S11).
- Avant le sprint :
  - `3bd0a81` : numéros imprimés ;
  - `948fa1f` : scénario de la vraie application ;
  - `dfad885` : guillemets ;
  - `d8e9bfc` : liens de Krefeld ;
  - `b760e23` : titres ;
  - `b5e1a6f` : Réglages ;
  - `8b8b840` : inventaire.

## 9. Décisions de Josué
1. Approuver la comparaison complète, puis remplacer la base principale par `experimental.db`.
2. Approuver ou non le retrait des 20 numéros (page privée `numeros-dans-texte\NUMEROS_DANS_LE_TEXTE.html`).
3. Libellé des retransmissions : faut-il écrire « hebdomadaires » ? Ce n'est pas vérifiable sur la page.
4. Plus tard : le PDF de Krefeld du 3 mars 1991, le chant « Here Is Love », les deux anciennes images de projection, les 3 sermons en double, les marges propres aux thèmes (4 à 18 %).

## 10. Ce qui bloque la publication
1. Accord sur la base, puis remplacement.
2. Décision sur les 20 numéros.
3. Installateurs TEST et FINAL : construction et vérification (taille, SHA-256, installation à côté, mise à jour qui garde les données).
4. Essais sur un deuxième écran : Frank EN, Bible SW. Puis l'essai télé de Josué.
5. Branche propre prête : `release/1.0.14-clean`, sans les images de sermons de `docs/projection-1.0.14` et `docs/titles-1.0.14` (gardées en local).

## 11. Prochaines actions, dans l'ordre
1. Josué lit `COMPARAISON_COMPLETE.html` et `NUMEROS_DANS_LE_TEXTE.html`, et donne ses décisions.
2. Si les 20 numéros sont approuvés : appliquer sur la copie, puis refaire intégrité, index, comparaison et projection de ces 19 paragraphes.
3. Remplacer la base (procédure écrite), refaire intégrité et suite complète.
4. Construire le TEST puis le FINAL ; noter tailles et SHA-256 ici et dans `docs/TEST_TV_1.0.14.md`.
5. Brancher un deuxième écran : Frank EN et Bible SW, puis l'essai télé de Josué.
6. Sur l'ordre de Josué : branche propre, envoi, brouillon de version avec le FINAL. Josué publie. Ensuite seulement, mise à jour du site : version, taille, SHA-256, nombre de documents de Frère Frank.

## Texte pour le brouillon de version GitHub
Titre : `MessageFlow Media 1.0.14`.
Corps : `docs/RELEASE_NOTES_1.0.14.md`, avec la partie entre commentaires gardée ou retirée selon la décision sur la base. Ajouter à la fin :
- la taille et le SHA-256 de `MessageFlowMediaSetup.exe` ;
- la ligne « Installation : télécharger, lancer, Windows peut demander “Informations complémentaires” puis “Exécuter quand même”. La mise à jour garde les chants d'église, les favoris et l'historique. »
