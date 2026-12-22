# MessageFlow 1.0.14 - Avancement

Branche : `fix/1.0.14`. Point d'étape du 21 décembre 2026.

**État : PAUSE le 21 décembre à 16 h 07, à la demande de Josué. Phase 2 terminée. Phases 1, 3 et 4 commencées, pas terminées. Pour reprendre : `RESUME_HERE.md`.**

| Partie | État |
|---|---|
| Phase 1 - Projection | Code écrit et testé. Contrôle de la bibliothèque arrêté à 59 479 textes sur environ 90 207. |
| Phase 2 - Settings | Terminée. |
| Phase 3 - Livres | 45 documents ajoutés dans une copie de la base, contrôlés. Base principale pas encore remplacée. |
| Titres et alignement | Code écrit et testé. Deuxième écran : 2 cas à refaire (voir plus bas). |
| Corrections d'après les PDF | Recherche des défauts commencée. Aucun texte corrigé. |
| Phase 4 - Installateurs | Version 1.0.14 écrite. Installateurs, envoi de la branche et brouillon : pas faits. |

Pause mémoire de 11 h 41 à 13 h 38 (37 à 577 Mo libres ; il faut 700 Mo pour lancer un gros travail).

## Phase 1 - Une seule règle de projection (code écrit, à vérifier)

### Pourquoi le texte était petit dimanche
1. La 1.0.13 limitait la Bible et les sermons à une ligne de 1/12 de la hauteur de l'écran, et pouvait réduire jusqu'à 0,65 fois cette taille (environ 1/18). Seuls les chants remplissaient l'écran.
2. L'interligne demandé (1,15) n'était pas appliqué par WPF. Mesure : 3 lignes à 100 px prenaient 399 px au lieu de 345, donc de la place était perdue.
3. Les tailles sont des fractions de l'écran : l'échelle Windows (100/125/150 %) n'est pas la cause de la petite taille. En revanche, la fenêtre du projecteur était placée sans tenir compte d'écrans à échelles différentes. C'est corrigé dans le code, à vérifier sur deux écrans. La correction du mode fenêtré de la 1.0.13 est toujours en place.

### Code écrit
- Même règle pour Bible, Branham, Frank, chants, cantiques, chants d'église et page libre : la plus grande taille qui tient, marges de 3 %, ligne entre 1/14 et 1/6 de la hauteur, sinon plusieurs pages.
- Interligne réel de 1,2 (à 1,15, l'encre dépassait de 1 px).
- Taille calculée avant l'affichage ; fenêtre du projecteur cachée pendant son déplacement.
- A- / A+ / Auto : effet sur la diapositive suivante seulement, puis retour à Auto.
- Texte gras ; noir pur sur fond clair.
- Le choix « taille de texte par défaut » est retiré des réglages, car il contredisait la règle.
- Les thèmes gardent leur propre marge (4 à 18 %) : à revoir face à la règle des 3 %.

### Preuves
- Galerie `docs\projection-1.0.14\` (gardée sur l'ordinateur de Josué, non publiée : elle montre du texte de sermon) : 170 images (5 tailles d'écran, 100 % et 150 %), 0 texte coupé.
- Contrôle ciblé de toute la bibliothèque (environ 90 207 textes, ancienne mise en page des titres) : arrêté à 59 479. 0 mot coupé, 0 débordement et 0 texte changé signalés ; 12 paragraphes sous la taille minimale :
  - 54-0301 §10 et 60-0306 §122 : corrigés dans le code et recontrôlés.
  - 65-1127E §42 et SWA62-0706 §103 : mots collés dans la base.
  - SWA62-0630E §155, SWA63-0317E §154, SWA63-1222 §17, FRN64-0802 §62 et FRN65-0718M §205 : ligne de titre ou d'en-tête aux mots collés dans le texte.
  - SWA65-0418E §39, FRN60-1208 §69 et FRN63-0707M §112 : cause pas encore cherchée.
- Premier défaut, au sermon 54-0301 §10 : une suite de quatre noms de peuples bibliques séparés par « … » et écrite sans espaces forçait une taille un peu sous le minimum (45,5 au lieu de 46) sur un écran 1024x768. Corrigé : la ligne peut finir après « … » ou un trait d'union. Le texte ne change pas. Un test a été ajouté.

## Phase 2 - Bouton Settings toujours visible

### Causes
1. La taille minimale de la fenêtre (1000x600) dépassait certains écrans, par exemple 1366x768 à 150 % (911x512 utiles). Le bas de la fenêtre, où se trouvait Settings, sortait de l'écran même en mode agrandi.
2. En quittant le mode agrandi, la fenêtre reprenait 1180x720, plus grand que ces mêmes écrans.

### Corrections
- Settings est dans la barre du haut, à côté de A- / Auto / A+, dans une colonne réservée.
- Le contenu de la fenêtre s'adapte à la place disponible : rien ne sort par le bas ou par la droite.
- À l'ouverture, à la restauration et au changement d'écran, la fenêtre est ramenée entière dans l'écran.

### Contrôle dans la vraie application
Chaque cas a été reproduit en donnant à la fenêtre la place utile exacte de cet écran et de cette échelle (barre des tâches déduite), sur un écran à 100 %. WPF calcule la même disposition ; seul le nombre de pixels de la capture change.

| Écran | 100 % | 125 % | 150 % |
|---|---|---|---|
| 1280x720 | 16 boutons sur 16 | 16 sur 16 | 16 sur 16 |
| 1366x768 | 16 sur 16 | 16 sur 16 | 16 sur 16 |
| 1920x1080 | 16 sur 16 | 16 sur 16 | 16 sur 16 |

- Chaque case a été contrôlée fenêtre agrandie et non agrandie : 18 cas, 0 bouton hors de la fenêtre, Settings toujours visible.
- Essai réel sur l'écran principal à 150 % : fenêtre placée à moitié dehors, agrandie, puis restaurée. Elle revient entière dans l'écran.
- Captures : `docs\settings-1.0.14\` (20 images).
- Tests `WorkspaceScaleTests` : 6 sur 6.

PHASE 2 TERMINÉE 🏆

## Phase 3 - Tous les livres dans l'application

Tableau complet, un fichier par ligne : `docs\LIBRARY_INVENTORY_1.0.14.md`.

### Ce qui manquait
- Les 2 209 PDF de sermons de Frère Branham sont tous dans l'application (1203 anglais, 384 français, 622 swahili).
- **45 documents de Frère Frank manquaient, dont « Traditional Christianity »** : 12 livres et brochures, 2 lettres circulaires (octobre 2007, fin 2018), 31 réunions en anglais. Ensemble : 8 752 paragraphes.
- Chants : tous les PPTX lisibles des deux dossiers et les 203 cantiques du recueil y sont déjà.
- Les dossiers `_Organized` et `_Organized_Clean` ne contiennent que des copies.

### Contrôles sur une copie de la base
- Textes identiques à l'extraction des PDF : 45 documents sur 45, 0 différence.
- Aucun doublon ajouté : le document le plus proche d'un texte existant n'a que 19 % de passages communs.
- Intégrité de la base et des deux index de recherche : correcte.
- Titre tapé dans la recherche : le document sort en premier, 45 fois sur 45.
- Projection de chaque paragraphe ajouté : 0 mot coupé, 0 débordement, 0 texte changé, rien sous la taille minimale, aux trois tailles d'écran contrôlées (1920x1080, 1366x768, 1024x768).

### Catégories et filtres
- L'application a un filtre « Brother Frank ». Livre, lettre ou réunion est écrit sur la carte du résultat ; il n'y a pas de filtre séparé « Books » ou « Circular letters ».
- Aucun texte de Frère Frank en swahili dans les sources, donc pas de filtre « Brother Frank » dans cette langue.

### « Traditional Christianity »
C'est un scan de 191 pages. Deux lectures automatiques ont été comparées ligne par ligne. Environ 580 lignes différentes ont été vérifiées à l'œil sur l'image de la page. Une faute commune aux deux lectures reste possible.

### Laissés dehors
- Lettre d'avril 2009 : police abîmée sur 8 pages, elle reste cachée.
- Lettre d'avril 1998 : aucun PDF complet trouvé.
- `1991-03-03-1000-Krefeld-english.pdf` : fichier fabriqué en 2026 sans origine officielle. À confirmer par Josué.
- « Here Is Love, Vast as the Ocean » : trouvé seulement dans un vieux fichier Word mélangé. À confirmer par Josué.
- `AHADI ZOTE ZA MUNGU.pptx` et `AMENIWEKA HURU KWELI.pptx` : fichiers vides.

### Reste à faire
- Mettre la nouvelle base à la place de l'ancienne quand le contrôle de la bibliothèque (phase 1) sera fini : il lit la base actuelle.

## Titres et alignement (demande de Josué après essai sur le vrai deuxième écran)

La taille du corps et le remplissage de l'écran étaient bons : la règle n'a pas changé. Deux points ont été corrigés.

### Titres
- Avant : 4 % de la hauteur de l'écran, partout. Trop petit pour le fond de l'église.
- Maintenant : **8 %, soit deux fois plus grand**, quand le titre tient sur une ligne (« John 3:16 », « 25. I SURRENDER ALL »). Un titre un peu plus long prend 7 % ou 6 %.
- Un titre long passe sur deux lignes de longueur égale, à 6 %, 5 % ou 4,5 %. Jamais coupé, jamais modifié. « Paragraphe 12 » reste entier sur sa ligne.
- Limite : les titres de plus de 120 caractères environ gardent l'ancienne taille de 4 %, sur 3 ou 4 lignes. Plus grands, ils prendraient la place du texte.
- La taille du titre ne change pas entre les paragraphes 1 à 999 d'un même sermon.

### Alignement
- Titre en haut au centre ; texte centré dans la largeur et dans la hauteur qui reste. Même mise en page pour la Bible, Branham, Frank, les chants, les cantiques, les chants d'église et les pages libres.
- Différence trouvée : une page libre plaçait son titre au milieu de l'écran, collé au texte. Il est maintenant en haut.
- « Page 1 sur 2 » est aussi au centre (avant : à droite).
- Un alignement choisi par l'opérateur pour une page libre ou un chant d'église est respecté.

### Prix pour le corps du texte
- Taille du corps : 2,7 % de moins en moyenne, 8 % de moins au pire, et jamais sous le minimum. Une seule page de plus sur 270 images.

### Contrôles
- 143 tests de projection réussis, dont les nouveaux tests des titres.
- 271 images aux cinq résolutions, à 100 % et 150 % : 0 texte coupé, 0 titre coupé, tout centré.
- Images avant / après : `docs\titles-1.0.14\` (une planche par résolution) (gardée sur l'ordinateur de Josué, non publiée : elle montre du texte de sermon).
- Deuxième écran réel : nouveaux titres essayés le 21 décembre, dans la vraie application :

  | | Bible | Branham | Frank | Cantique | Chant |
  |---|---|---|---|---|---|
  | EN | bon | bon | **à refaire** | bon | bon |
  | FR | bon | bon | bon | recueil en anglais seulement | bon |
  | SW | **à refaire** | bon | aucun texte dans cette langue | recueil en anglais seulement | bon |

  « Bon » : la capture mesure un texte dans l'écran, large de 81 à 93 % et haut de 75 à 92 %. EN Frank : l'outil d'essai n'a pas trouvé de long paragraphe dans « Traditional Christianity ». SW Bible : la fenêtre ChatGPT est passée devant et la projection ne s'est pas ouverte. Les captures FR et SW ont été regardées à l'œil : bonnes.
- Bibliothèque entière avec les nouveaux titres : en cours (soirée du 21 décembre), sur la copie avec les 45 documents.

## Corrections d'après les PDF : faites sur une copie expérimentale

Rapport complet et listes avant / après : dossier privé `E:\MessageFlow Private\audit-1.0.14\`, jamais dans Git (le dépôt est public).

- 2 241 sermons de Frère Branham comparés à leurs PDF, en lecture seule.
- 302 en-têtes de page dans le texte, 37 paragraphes aux mots collés, 61 espaces manquantes devant un signe, 14 fins de titre au début du §1 : chaque cas a été vu sur l'image du PDF.
- 13 478 traits d'union perdus en fin de ligne : 11 378 prouvés avec une règle plus stricte, 2 100 laissés tels quels.
- Autre constat : dans 50 sermons, nos numéros de paragraphe sont décalés par rapport au PDF (environ 11 800 paragraphes). Solution proposée : une table séparée avec le numéro imprimé ; textes, identifiants, favoris et historique inchangés.

### Copie expérimentale (accord de Josué, 21 décembre)
- Base principale et copie des 45 documents : inchangées (SHA-256 vérifiés).
- 11 021 paragraphes corrigés sur 547 988. Tout le reste est identique : Bible, chants, titres, favoris, historique, identifiants.
- Intégrité, deux index de recherche, clés étrangères : ok. 11 021 paragraphes sur 11 021 retrouvés par la recherche.
- Favoris : ils restent sur le bon paragraphe après une mise à jour (24 444 essais).
- Numéros imprimés : table séparée, 53 sermons, 12 268 numéros, suites complètes. Les 17 cas difficiles ont été vus sur la page du PDF.
- Application : affichage, projection, recherche, favoris et historique montrent le numéro imprimé ; « 17 (suite) » pour un morceau sans numéro ; deux endroits proposés quand le PDF imprime deux fois le même numéro.
- Tests : 10 nouveaux et 32 tests de textes, fenêtres et stabilité, tous réussis.
- Projection des 11 021 paragraphes corrigés, à trois tailles d'écran : 33 063 mises en page, 0 texte coupé, 0 débordement, 0 texte changé ; 14 808 sont en plusieurs pages.
- Essai dans la vraie application en EN, FR et SW : le numéro imprimé trouve le bon paragraphe ; en SW, les deux endroits sont proposés et le deuxième s'ouvre. 0 échec.
- Suite complète sur la copie expérimentale : 543 tests, tous réussis, y compris la recherche biblique sous 300 ms (limite inchangée, ordinateur calme). 35 tests ont été relancés : il manquait le chemin du projet dans mon réglage.
- Bibliothèque entière (copie des 45 documents, sans les corrections) : 92 987 textes, 243 933 mises en page, 0 texte coupé, 0 débordement, 0 texte changé. 9 textes passaient sous la taille minimale sur un écran 1024×768 :
  - 8 à cause de mots collés : ils sont corrigés dans la copie expérimentale, et la projection des paragraphes corrigés les passe ;
  - 1 à cause des guillemets à l'allemande (»mot«) dans un document de Frère Frank : la règle française rendait insécables les espaces autour d'eux et collait une longue suite de mots. Corrigé à l'affichage seulement ; les 3 522 textes qui ont ces guillemets ont été recontrôlés : 0 échec.
- **Le remplacement de la base principale attend un accord séparé de Josué.**

## Soirée du 21 décembre
- Les 45 documents de Frère Frank ont été relus dans la copie : 8 752 paragraphes identiques à l'extraction ; Bible, chants et anciens sermons inchangés.
- Sauvegarde vérifiée de la base principale (même SHA-256) : `database\backups\messageflow_before_1.0.14_20261221.db`.
- Liens de Krefeld (site et transmissions) ajoutés dans Settings et sur le site, en EN, FR et SW, avec la mention « indépendant, non affilié ». Vus dans la vraie application et sur le site local. Rien n'est mis en ligne.
- Les photos du deuxième écran en FR et SW ont été regardées à l'œil : titres en haut au centre, texte centré, rien de coupé.
- Contrôle de toute la bibliothèque avec les nouveaux titres : en cours, sur la copie qui contient les 45 documents.
- Deuxième écran absent ce soir : Frank en anglais et Bible en swahili restent à essayer.

## Phase 4 - Contrôle réel et installateurs (commencée)
- Version 1.0.14 dans l'application et les installateurs.
- Suite complète : 520 tests réussis sur 521. L'échec est une limite de temps : une recherche biblique a pris 310 ms pour 300 ms permis, pendant que deux autres gros contrôles tournaient. Le bon verset sortait en premier. Remesuré ordinateur calme : réussi.
- Reste : essais sur deux écrans en EN, FR et SW, installateurs TEST et FINAL, SHA-256, branche poussée, brouillon de release sans publication.

## Matin du 22 décembre (décisions de Josué)
- Base principale : **pas remplacée**. Copie expérimentale et sauvegardes gardées telles quelles jusqu'à l'accord final.
- Suite complète des tests sur le dernier code (commit 9bc8c7b) et la copie expérimentale : 545 sur 545 (543 + 2 nouveaux tests des guillemets), y compris la recherche biblique sous 300 ms.
- Copie expérimentale revérifiée : intégrité ok, clés étrangères 0 problème, deux index de recherche ok, SHA-256 inchangé (95CEE575…).
- Numéros imprimés : 53 sermons, 13 629 paragraphes, aucune ligne orpheline ; les 50 suites complètes sans trou ni doublon (hors SWA62-0318, imprimé deux fois). Pour 57-0908E, 57-0922E et 60-0710, la table ne porte que les numéros absorbés : c'est voulu.
- Liens de Krefeld : mêmes adresses dans l'application et le site, textes en EN, FR et SW, mention « non affilié » dans les trois langues ; les deux adresses répondent ; le site compile (TypeScript). Rien n'est mis en ligne.
- 20 numéros imprimés restés dans le texte (19 paragraphes) : tous retrouvés dans la marge du PDF, dans la petite police des numéros. Page de revue privée préparée. **Rien n'est retiré** avant l'accord de Josué.

### Sermons en double, gardés tels quels pour la 1.0.14
- 63-0126, FRN60-0522M, FRN65-1125 : chacun est importé deux fois depuis le même PDF (fichiers « (1) »).
- Effet connu : un favori peut retomber sur le jumeau, qui a le même titre, le même numéro et le même texte (60 cas sur 24 444 essais).
- À étudier après la 1.0.14 : garder une seule copie et rattacher favoris et historique à elle.

### Reste avant la publication
1. Accord de Josué sur la comparaison complète, puis remplacement de la base principale.
2. Décision de Josué sur les 20 numéros.
3. Essais sur un deuxième écran : Frère Frank en anglais, Bible en swahili.
4. Ensuite seulement : installateurs TEST et FINAL avec SHA-256, branche propre sans images de sermons, brouillon de version (sur ordre de Josué).

# Sprint final de stabilisation (22 décembre)

## S1 - État actuel
| Fait | En attente de Josué | Bloqué (matériel) |
|---|---|---|
| Règle de projection unique, titres à 8 %, alignement | Remplacement de la base principale | Deuxième écran : Frank EN, Bible SW |
| Settings toujours visible | Retrait des 20 numéros restés dans le texte | |
| 45 documents de Frère Frank dans la copie | PDF Krefeld du 3 mars 1991, chant « Here Is Love » | |
| Corrections d'après les PDF, sur la copie expérimentale | Anciennes images de projection (gardées) | |
| Numéros imprimés (table séparée) | Installateurs TEST et FINAL (après accord sur la base) | |
| Liens de Krefeld (application et site) | Envoi de la branche et brouillon de version | |
| Suite complète : 545 sur 545 (commit 9bc8c7b) | | |
| Bibliothèque entière : 92 987 textes, 0 coupé | | |

Base principale et copie des 45 documents : SHA-256 inchangés. Aucun travail lourd en cours.

## S2 - Fidélité aux sources (simulation seulement)
- 20 numéros imprimés restés dans 19 paragraphes : simulation faite sur une copie en mémoire. Le résultat retire exactement 20 numéros et 20 espaces (80 caractères), et rien d'autre ; chaque numéro n'apparaît qu'une fois dans son paragraphe. **Rien n'est appliqué.** Preuves et page de revue : dossier privé `numeros-dans-texte`.
- Les 11 795 changements de la copie expérimentale ont chacun leur sermon et leur page de PDF ; les PDF des 1 614 sermons concernés sont lisibles.
- Gardés tels quels : les 3 sermons en double, le chant « Here Is Love » (absent), les 2 anciennes images de projection.
- Le PDF anglais `1991-03-03-1000-Krefeld-english.pdf` reste dehors. Les trois documents du 3 mars 1991 de la base (EN020, FR502, FR503) sont des retransmissions officielles, déjà dans la base principale.

## S3 - Base et bibliothèque (copie expérimentale seulement)
- Intégrité, clés étrangères et deux index de recherche : bons (contrôle du 22 décembre, SHA-256 inchangé depuis).
- Comptes, base principale → copie : sermons 3 093 → 3 138 (+45), paragraphes 539 236 → 547 988 (+8 752) ; versets 93 373, chants 1 340 et sections 8 869 identiques.
- Aucun identifiant ancien perdu. Comparaison ligne par ligne déjà faite : seuls les 11 021 paragraphes approuvés ont un texte différent.
- 45 documents de Frère Frank (anglais) : 31 réunions, 12 livres, 2 lettres circulaires, 8 752 paragraphes. Chacun est retrouvé par la recherche.
- Sauvegarde `messageflow_before_1.0.14_20261221.db` : même SHA-256 que la base principale.
- Procédure de remplacement et de retour en arrière : `docs/DATABASE_REPLACEMENT_1.0.14.md`. **Base principale pas remplacée.**

## S4 - Numéros imprimés
- Table séparée `PrintedParagraphNumbers` : 53 sermons, 13 629 paragraphes, aucune ligne orpheline. Les identifiants internes ne changent pas.
- 50 suites complètes, sans trou ni doublon. SWA62-0318 imprime deux suites ; pour 57-0908E, 57-0922E et 60-0710, la table ne porte que les 4 numéros absorbés, vus sur le PDF.
- Les 17 cas difficiles ont été vus sur la page du PDF :
  - 14 : deux paragraphes imprimés réunis dans un des nôtres (« 264-265 ») ;
  - FRN57-0922E : 285 et 286 sont dans un même paragraphe ;
  - SWA62-0318 : le petit « 2 » est dans le titre de la 2ᵉ partie ; ce n'est pas un numéro.
- **Aucun numéro deviné, aucun cas non résolu.** Un morceau sans numéro s'affiche « 17 (suite) » ou « (sans numéro imprimé) ».
- Le numéro imprimé apparaît partout : liste, sous-titre de la projection, « déjà projeté », favoris, historique, recherche par numéro. Quand un numéro est imprimé deux fois, l'application propose les deux endroits, avec la page et les premiers mots.
- Navigation précédent / suivant : elle suit l'ordre stocké, qui est celui du PDF.
- Preuves :
  - 10 tests dédiés, dans la suite de 545 ;
  - scénario dans la vraie application, en EN, FR et SW, 0 échec ;
  - favoris et historique : 24 444 essais, tous sur le bon texte (60 sur un jumeau identique).

## S5 - Qualité de la projection
- Valeurs dans le code :
  - marges de 3 % ;
  - ligne entre 1/14 et 1/6 de la hauteur, interligne 1,2 ;
  - titre court à 8 % (puis 7 % et 6 %), titre sur deux lignes à 6, 5 ou 4,5 % ;
  - texte centré, plusieurs pages si nécessaire.
- Images d'essai :
  - `docs\projection-1.0.14` : Bible, Branham, Frank et cantiques, à 1024×768, 1280×720, 1366×768, 1920×1080 et 3840×2160, à 100 % et 150 % ;
  - `docs\titles-1.0.14` : planches avant / après.
  - Ces deux dossiers restent sur l'ordinateur de Josué et ne sont pas publiés : ils montrent du texte de sermon.
- Toute la bibliothèque, à 1920×1080, 1366×768 et 1024×768 :
  - 92 987 textes, 0 mot coupé, 0 débordement, 0 texte changé ;
  - les 9 textes sous la taille minimale sont réglés (voir plus haut) ;
  - les 11 021 paragraphes corrigés aussi : 0 défaut.
- Guillemets »mot« (correction du 21 décembre) : 3 522 textes recontrôlés, 0 échec, 2 tests ajoutés.
- Pages libres et chants d'église : tests de mise en page (`FreePageTests`, `ChurchSongTests`) dans la suite de 545.
- Taille calculée avant l'affichage, et fenêtre du projecteur cachée pendant son déplacement : aucun changement de taille visible.
- Limite connue : un thème choisi par l'opérateur garde sa propre marge (4 à 18 %, réglable dans l'éditeur de thème). Sans thème, la marge est de 3 %.
- Rien n'a été relancé : aucune mise en page n'a changé depuis ces contrôles.

## S6 - Recherche et performance
Chaque recherche a ses tests dans la suite de 545 (tous réussis, commit 9bc8c7b, sur la copie expérimentale) :

| Recherche | Tests |
|---|---|
| Titres, dates sous toutes formes, codes, mois en FR et SW | `SermonFinderTests` |
| Phrases prononcées, fautes de frappe, accents, nombres en lettres ou en chiffres | `SermonPhraseSearchTests` |
| Dans un sermon ouvert : phrase ou numéro | `SermonPhraseSearchTests`, `PrintedParagraphNumbersTests` |
| Références bibliques, livre ou chapitre puis mots, abréviations, « vous » = thee, thou, ye | `SmartBibleSearchTests` |
| Chants et anciennes graphies (mots élidés) | `PoeticElisionSearchTests`, `ChristianHymnalTests` |
| Frère Frank (lieu et année, auteur) | `SermonFinderTests`, `SermonPhraseSearchTests` |
| Numéros imprimés | `PrintedParagraphNumbersTests` |

- Performance : « 30 vraies phrases bibliques sous 300 ms » réussi deux fois, ordinateur calme (21 et 22 décembre). La limite n'a pas été changée. L'échec du 21 décembre (310 ms) venait de deux gros contrôles qui tournaient en même temps.
- Sans internet : le code de l'application n'appelle aucun service web. Seuls les deux liens de Krefeld ouvrent le navigateur, et ils le disent.

## S7 - Non-régression complète
Passage complet dans la vraie application 1.0.14, sur la copie expérimentale : 26 contrôles par langue, en SW, EN et FR, plus 8 vidéos par langue.
Il couvre :
- recherche et ouverture de prédications, recherche dans une prédication, numéros imprimés, flèches sur 30 diapositives, favoris ;
- Frère Frank, Bible, chants ;
- fond noir ou blanc, pages libres (texte, thèmes, image), écran noir et logo au clavier ;
- historique, fermeture et réouverture ;
- vidéos (lecture, pause, avance, volume, boucle, projection, vidéo abîmée).

Premier passage : 0 plantage, 0 projection perdue, 0 fenêtre bloquante, 5 échecs. Deux vrais défauts, corrigés :
1. **SW, numéro imprimé deux fois** : après le choix d'un des deux endroits, le clavier restait sur le bouton. Entrée recliquait le bouton au lieu de projeter, et Échap faisait quitter la prédication. Le clavier revient maintenant dans la recherche de la prédication, comme quand le numéro n'existe qu'une fois. Commit `f4b72e2`. Le scénario vérifie désormais Entrée et Échap.
2. **Page libre** : une page avec une image, passée au type « Vidéo », essayait de lire l'image comme une vidéo et affichait « impossible de lire » (EN et FR). Une page ne montre maintenant qu'un fichier de son propre type ; l'image est gardée si l'on revient au type « Image ». Commit `1f98ccb`, 6 tests ajoutés.

Second passage, limité aux contrôles touchés (3ᵉ et dernier essai par langue) : 0 plantage, 1 échec, en anglais seulement.
- La « pause » de la vidéo de 200 Mo n'a pas tenu : la position est retombée de 9 s à 0 s.
- Cause, vue dans le journal : MessageFlow fait une copie légère des vidéos lourdes, en 27 s ici. Quand elle est prête, **l'aperçu** passe sur cette copie et repart à 0, avec le message « vidéo optimisée ».
- Le contrôle avait mis la vidéo en pause pendant cette préparation.
- La vidéo projetée n'est jamais remplacée : c'est voulu, et le code le vérifie (`!IsDraftLiveVideo`).
- Le même contrôle passe en SW et en FR. Le contrôle n'est pas modifié : plus d'essai disponible pour le vérifier.

Tests ciblés après les corrections : 105 sur 105 (pages libres, vidéo, clavier, numéros, liaisons de fenêtres, textes).
Éditeur de chants d'église, import, export et sauvegardes, code PIN, démarrage et reprise après plantage : couverts par la suite (`ChurchSong*`, `InstallerSurvivalSteps`, `StabilityTests`). Ce code n'a pas changé en 1.0.14.

## S8 - Trois langues
- Le passage complet ci-dessus a tourné en SW, EN et FR : menus, recherche, titres projetés, navigation et messages dans chaque langue. 0 changement de langue inattendu.
- Tests de textes : `NoHardCodedStringsTests` (aucun texte en dur) et `Localization` dans la suite de 545. Les 3 nouveaux textes des numéros imprimés existent dans les trois langues.
- Les textes religieux ne sont jamais traduits par l'application : chaque langue montre ses propres sources.
- Changer de langue ne touche ni les favoris, ni l'historique, ni les chants d'église : ils sont gardés dans la base et dans les fichiers de l'utilisateur, pas dans les réglages de langue.

## S9 - Krefeld et site
- Deux adresses, identiques dans l'application (Réglages) et dans le site (pied de page) :
  - `https://www.freie-volksmission.de/`
  - `https://hub.freie-volksmission.de/transmissions/`

  Les deux répondent (HTTP 200).
- Textes en EN, FR et SW :
  - « Original sources / Sources originales / Vyanzo asilia » ;
  - « Krefeld broadcasts / Retransmissions de Krefeld / Matangazo ya Krefeld » ;
  - mention « non affilié, non approuvé » dans les trois langues, dans l'application et dans le site.
- Le mot « hebdomadaires » n'est pas ajouté : la page des retransmissions ne permet pas de le vérifier (application JavaScript). Question pour Josué.
- Site local (serveur de développement, rien de mis en ligne) :
  - l'accueil et la page de téléchargement répondent dans les trois langues, sans erreur dans la console ;
  - TypeScript compile ;
  - captures en bureau (1440 px) et en mobile (375 px) : le pied de page reste lisible et en colonnes.
- Le site affiche toujours la version publiée : 1.0.13, 697 Mo, SHA-256 `D3C8FADD…`. Aucun changement de design, de logo, de couleurs ni de thème clair.
- À mettre à jour seulement à la publication : version, taille, SHA-256, et nombre de documents de Frère Frank dans le tableau de la bibliothèque (+45 en anglais).

## S10 - Deux écrans réels
- Écrans branchés ce matin : **un seul** (`DISPLAY1`, 1920×1080). Aucun essai physique n'a été fait aujourd'hui, et aucun n'est déclaré à partir de captures.
- Déjà fait sur un vrai deuxième écran (21 décembre) : Bible, Branham, cantique et chant en EN ; Bible, Branham, Frank et chant en FR ; Branham et chant en SW.
- **En attente :**
  - Frère Frank en anglais (le dernier essai n'avait pas trouvé de long paragraphe) ;
  - Bible en kiswahili (une fenêtre était passée devant la projection).

  Les mêmes essais vérifieront les grands titres, l'alignement, les passages courts et longs, le passage d'une page à l'autre et la place de la fenêtre sur le projecteur.
- Commande pour l'essai automatique, quand l'écran est branché et que personne ne touche l'ordinateur :
  - `OperatorScenarios.exe --app <MessageFlow.App.exe> --langs en --only frank`
  - `--langs sw --only bible`

  L'outil se trouve dans `E:\Cache\mf\artifacts15\bin\OperatorScenarios\release`.
- Liste d'essai à la main pour Josué : `docs/TEST_TV_1.0.14.md`, 25 minutes.

## S11 - Tests finaux et préparation des installateurs
- Suite complète sur le code actuel (commit 52e2e12) et la copie expérimentale : **551 réussis, 0 échoué, 0 ignoré** (545 + 6 nouveaux tests des pages libres). La recherche biblique sous 300 ms passe.
- Version 1.0.14 dans `MessageFlow.App.csproj` (1.0.14.0) et dans `messageflow.iss`. L'installateur TEST (`/DBeta`) s'installe à côté de la version de l'église, sous un autre nom et dans un autre dossier.
- Outils présents : Inno Setup (`Inno Setup 6\ISCC.exe` dans le dépôt), ffmpeg 9.0.1, Python.
- Sécurité :
  - le contrôle de l'installateur (`verify-library.py`) attend 1 399 sermons anglais, c'est-à-dire la nouvelle base ;
  - un installateur construit par erreur avec l'ancienne base (1 354) échoue.
- **Installateurs pas construits** : ils attendent l'accord de Josué sur la base.
- Commandes après l'accord, dans le dossier du dépôt, une seule à la fois :
```powershell
$db = "E:\My Projects\MessageFlow\database\messageflow.db"   # après le remplacement approuvé
pwsh -File tools\Installer\build-installer.ps1 -DatabaseFile $db -WorkRoot E:\Cache\mf\inst-test -Beta
New-Item -ItemType Directory -Force "E:\MessageFlow Releases\1.0.14-beta" | Out-Null
Copy-Item E:\Cache\mf\inst-test\MessageFlowMediaSetup.exe "E:\MessageFlow Releases\1.0.14-beta\MessageFlowMediaSetup-TEST.exe"
pwsh -File tools\Installer\build-installer.ps1 -DatabaseFile $db -WorkRoot E:\Cache\mf\inst-final
New-Item -ItemType Directory -Force "E:\MessageFlow Releases\1.0.14" | Out-Null
Copy-Item E:\Cache\mf\inst-final\MessageFlowMediaSetup.exe "E:\MessageFlow Releases\1.0.14\MessageFlowMediaSetup.exe"
Get-ChildItem "E:\MessageFlow Releases\1.0.14*\*.exe" | ForEach-Object { "{0}  {1}  {2}" -f (Get-FileHash $_).Hash, $_.Length, $_.FullName }
```
- Après la construction, à vérifier :
  - installer le TEST à côté de la version de l'église, puis l'ouvrir ;
  - la version affichée est 1.0.14 ;
  - les chants d'église, les favoris et l'historique sont gardés ;
  - la taille et le SHA-256 de chaque installateur sont notés.

## S12 - Préparation de la publication
- Notes de version EN et FR (`docs/RELEASE_NOTES_1.0.14.md`) :
  - ajoutées : la correction de la page libre et celle des guillemets ;
  - limite connue ajoutée : les 3 sermons en double ;
  - la partie « Plus proche des livres imprimés » est entre commentaires : à garder seulement si la base est approuvée.
- Remplacement de la base et retour en arrière : `docs/DATABASE_REPLACEMENT_1.0.14.md`.
- Commandes des installateurs : S11. Essai télé : `docs/TEST_TV_1.0.14.md`. Texte du brouillon GitHub : fin du rapport final.
- Contrôle de ce qui partirait :
  - un extrait de sermon dans un test et dans les notes, remplacé par des mots inventés (`91c8c74`) ;
  - les images de projection de `docs/projection-1.0.14` et `docs/titles-1.0.14` montrent du texte de sermon : elles sont absentes de cette branche publiée (`release/1.0.14-clean`) ;
  - aucun courriel, chemin personnel ni mot de passe dans les fichiers modifiés.
- `RESUME_HERE.md` mis à jour, `docs/FINAL_REPORT_1.0.14.md` créé.

## Licence, site et préparation (22 décembre, suite)

### F1 - Licence
- `LICENSE` (licence gratuite pour les églises, © 2026 Josué Kabuya) : texte inchangé.
- `NOTICE.md` : complété avec les endroits où se trouvent les licences tierces dans l'installation, et les bibliothèques qui manquaient.
- **Installateurs TEST et FINAL** (même script ; seul `/DBeta` diffère) :
  - une page « Licence » s'affiche pendant l'installation ; il faut l'accepter pour continuer ;
  - le titulaire des droits est maintenant écrit « Josué Kabuya » (copyright du fichier d'installation, avis de l'église) ; avant, c'était « MessageFlow Media project author » ;
  - le dossier installé contient `LICENSE.txt`, `NOTICE.md`, `licenses\` (textes des licences tierces) et `ffmpeg\LICENSE.txt` ;
  - la construction s'arrête si un de ces fichiers manque, ou si FFmpeg ne fournit ni son texte GPL ni le lien exact de son code source.
- **Application** : nouvelle partie « À propos » dans les Réglages, avec :
  - la version, le titulaire et « gratuit pour les églises » ;
  - un bouton « Licence et mentions » qui ouvre LICENSE, NOTICE.md et la liste des composants tiers, sans internet ;
  - libellés en EN, FR et SW. Le texte de la licence reste en anglais, et une phrase l'indique.
- Composants tiers vérifiés, tels qu'ils sont livrés :

  | Composant | Licence | Comment l'obligation est remplie |
  |---|---|---|
  | LibVLC 3.0.24 et LibVLCSharp 3.10.2 | LGPL 2.1 ou ultérieure | DLL séparées et non modifiées ; texte LGPL et liens du code source livrés |
  | FFmpeg 9.0.1 (gyan.dev) | GPL v3 | Programme séparé non modifié ; texte GPL, version exacte et lien vers le commit source livrés |
  | Bibliothèques .NET | MIT | Texte de licence et avis tiers de Microsoft livrés |
  | SQLitePCLRaw | Apache 2.0 | Licence livrée |
  | PdfPig | Apache 2.0 | Licence du dépôt source livrée ; le paquet lui-même n'indique pas sa licence |
  | SQLite | Domaine public | Rien à livrer |

  Je n'affirme rien d'autre que ce que montrent ces fichiers.
- Limites, sans avis juridique :
  - pour la GPL, livrer le lien du code source est l'usage courant, mais l'offre écrite ou le code source complet joint reste la voie la plus sûre ;
  - PdfPig : il faudrait confirmer d'où vient la version « custom-5 ».
- Tests :
  - 8 nouveaux tests de licence ;
  - les tests des textes, des fenêtres et de l'installateur : 33 sur 33 ;
  - le script d'installation compile avec Inno Setup, essai fait avec des fichiers factices.

  La page de licence de l'assistant n'a pas été regardée à l'écran : l'ordinateur était utilisé. Ce point est ajouté à l'essai télé.

### F2 - Pied de page du site
- Trois colonnes sur ordinateur, deux sur tablette, une seule sur téléphone. Le logo, les couleurs, les polices et le thème clair n'ont pas changé.
  1. **MessageFlow Media** : logo et description.
  2. **Sources originales** :
     - Voice of God Recordings (`https://branham.org/`, site officiel de VGR ; cette adresse n'était pas dans la consigne) ;
     - Freie Volksmission Krefeld (`https://www.freie-volksmission.de/`) ;
     - « Weekly sermon transmissions » (`https://hub.freie-volksmission.de/transmissions/`).
  3. **Ressources** : Télécharger (`/download`), Licence (le fichier LICENSE du dépôt GitHub), GitHub, Contact.
- « Weekly » est utilisé, comme Josué l'a confirmé d'après le courriel du frère Peter. Traductions :
  - FR : « Retransmissions hebdomadaires des prédications » ;
  - SW : « Matangazo ya mahubiri ya kila wiki ».
- Bas de page :
  - « © 2026 Josué Kabuya » (avant : « © 2026 MessageFlow Media ») ;
  - projet indépendant, gratuit pour les églises ;
  - textes reproduits tels qu'ils figurent dans leurs sources originales, sans réécriture, résumé ni traduction par MessageFlow Media ;
  - les mentions « non affilié, non approuvé » pour VGR et pour la Freie Volksmission sont gardées.
- Vérifié sur le site local, rien de mis en ligne :
  - TypeScript et ESLint sans erreur ;
  - les 7 liens dans les trois langues ; les 3 adresses externes répondent (HTTP 200) ;
  - changement de langue avec les boutons EN, FR et SW du site, sans traduction automatique du navigateur ; `lang` de la page correct ;
  - captures du pied de page en 1440 px et 375 px.
- Inchangé : version affichée 1.0.13, taille 697 Mo, SHA-256 `D3C8FADD…`.

### F3 - Sources et base
Contrôle seulement ; aucune écriture dans aucune base.
- La base principale `75AFE0B2…` n'a pas bougé depuis le 17 décembre : 3 093 sermons, 539 236 paragraphes, pas de table des numéros imprimés. Sa sauvegarde a la même empreinte.
- Copies : `import.db` `EF49EC5F…` et `experimental.db` `95CEE575…` ont la même empreinte qu'hier soir. Les 20 numéros imprimés sont donc toujours dans le texte, en attente de ton examen cas par cas.
- Les 3 sermons en double (63-0126, FRN60-0522M, FRN65-1125) sont toujours là, deux fois chacun.
- Toujours exclus : le PDF anglais de Krefeld du 3 mars 1991 et le chant « Here Is Love ». Rien n'a été ajouté depuis le dernier contrôle.

### F4 - Préparation de la publication
- **Branche propre `release/1.0.14-clean`**, locale, non envoyée :
  - un seul commit (`MessageFlow Media 1.0.14`) au-dessus du `main` publié ;
  - mêmes fichiers que `fix/1.0.14`, sauf les 179 images de sermons de `docs/projection-1.0.14` et `docs/titles-1.0.14`, qui ne sont dans aucun de ses commits ;
  - les captures des Réglages (`docs/settings-1.0.14`) restent : elles ne montrent que l'interface ;
  - aucun fichier privé d'audit, aucun chemin personnel ; les seules adresses courriel ajoutées sont celles des avis tiers publiés par Microsoft ;
  - aucun code ne dépend des images retirées ;
  - dossier de travail : `E:\Cache\mf\clean-1014`.
- `fix/1.0.14` et tout son historique sont gardés tels quels. L'historique publié n'est pas réécrit.
- Suite complète sur le dernier code : **559 sur 559** (+8 tests de licence).
- **Répétition de construction** de l'installateur TEST avec `experimental.db`, dans `E:\Cache\mf\inst-rehearsal` (pas dans `E:\MessageFlow Releases`) :
  - réussie en 7 min 28 ; 707 963 495 octets ;
  - contrôles de la bibliothèque : 1 399 / 1 117 / 622 sermons, 560 / 499 / 281 chants, 3 Bibles ;
  - dans l'installation : `LICENSE.txt` (UTF-8, « Josué » correct), `NOTICE.md`, `licenses\` (6 fichiers), `ffmpeg\LICENSE.txt` et `ffmpeg\README.txt` (version 9.0.1, lien du commit source) ;
  - `experimental.db` est inchangée (`95CEE575…`).

  Ce n'est pas l'installateur à distribuer : les vrais TEST et FINAL seront construits après ton accord sur la base, avec les commandes de S11.
- Le second écran reste en attente : Frère Frank en anglais et Bible en kiswahili.

## Mise en œuvre finale (22 décembre, après l'accord de Josué)

### G1 - Les 20 numéros imprimés retirés du texte
- Accord de Josué le 22 décembre, avec la règle recommandée :
  - on retire le numéro et l'espace qui le suit ;
  - pour les cas 4, 5, 7, 8 et 9, seulement le chiffre, en gardant l'espace devant ;
  - rien d'autre.
- Appliqué sur `experimental.db`, sauvegardée avant sous `E:\Cache\mf\dbtest\experimental_before_20numbers_20261222.db` (`95CEE575…`). Après : `CA9E23DE…`.
- 19 paragraphes, 20 numéros, 75 caractères (60 chiffres et 15 espaces). Un contrôle de différence confirme qu'aucun mot, signe de ponctuation ou note de l'éditeur ([Ed.], [Mh.], [N.D.É.]) n'a bougé.
- La colonne de recherche est recalculée avec la fonction de l'application. Contrôle préalable : elle reproduit exactement la colonne enregistrée pour les 19 paragraphes.
- Les deux index de recherche sont mis à jour par les déclencheurs de la base.
- Les numéros imprimés restent dans leur table : 13 648 lignes avant et après. Les 19 paragraphes s'affichent toujours avec leurs deux numéros (par exemple « 307-308 »).
- **Vérifié à nouveau dans les PDF originaux, 20 sur 20** :
  - chaque numéro retiré est un numéro de marge (6,5 à 7,1 points, contre 10 à 10,9 pour le texte) ;
  - les mots autour de l'endroit se suivent dans le même ordre dans le PDF ; deux cas passent d'une page à l'autre.
- Preuves privées (hors Git) : `applique.json` (avant et après) et `planche-1.png` à `planche-4.png` dans `audit-1.0.14\numeros-dans-texte`.

### G2 - Base validée, puis base principale remplacée
- Validation de la copie corrigée (`CA9E23DE…`) :
  - `integrity_check` ok, clés étrangères 0 ;
  - `integrity-check` ok pour les deux index de recherche ;
  - 3 138 sermons (1 399 / 1 117 / 622) et 547 988 paragraphes, tous dans l'index ;
  - Bible, chants et sections identiques à la base 1.0.13 ; 13 648 numéros imprimés, aucun orphelin ;
  - aucun paragraphe vide, aucun sermon sans paragraphe ;
  - aucun identifiant perdu par rapport à la base 1.0.13 : les favoris et l'historique restent valables ;
  - les 19 paragraphes modifiés se retrouvent par leurs mots dans les deux index, et les numéros retirés n'y sont plus.
- Remplacement fait par une copie simple, MessageFlow fermé, avant cela sauvegarde vérifiée identique et aucun fichier `-wal` ou `-shm`.
- Base principale : `CA9E23DE…` (avant : `75AFE0B2…`). Sauvegardes gardées :
  - `database\backups\messageflow_before_1.0.14_20261221.db` (1.0.13) ;
  - `experimental_before_20numbers_20261222.db`.
- Retour en arrière : `docs/DATABASE_REPLACEMENT_1.0.14.md`.

### G3 - Contrôle qualité final
- Suite complète sur la nouvelle base principale : **559 réussis sur 559**, 0 ignoré. La recherche biblique sous 300 ms passe.
- Projection de **tous** les paragraphes des 11 sermons touchés par le retrait des numéros : 3 712 paragraphes à 1920×1080, 1366×768 et 1024×768, soit 11 136 mises en page :
  - 0 débordement, 0 mot coupé, 0 texte changé, 0 texte sous la taille minimale ;
  - plus petit texte en 1920×1080 : 64,5 px.
- Vraie application avec la nouvelle base, en SW, EN et FR : ouverture du plus long sermon, recherche dans un sermon, numéros imprimés, flèches sur 30 diapositives.
  - 0 échec, 0 plantage, 0 projection perdue, 0 fenêtre bloquante ;
  - FRN57-1002, numéro 500 (paragraphe modifié) : « Paragraphe 499-500 ».
- Règles de projection inchangées depuis S5, puisque le code de projection n'a pas changé :
  - titres grands sur une ligne (0,08 / 0,07 / 0,06 de la hauteur), plus petits seulement s'ils passent sur deux lignes ;
  - texte au plus grand possible, réduit seulement quand il ne tient pas, jamais sous le minimum (1/14 de la hauteur) ;
  - même marge et même alignement partout.

  Contrôle de toute la bibliothèque au sprint : 92 987 textes, 0 coupé, 0 débordement.
- Limites connues, inchangées :
  - les thèmes de page libre gardent leurs propres marges (4 à 18 %) ;
  - 3 sermons sont présents en double ;
  - l'aperçu d'une très grosse vidéo (200 Mo) repart du début quand sa copie légère est prête ; la vidéo projetée n'est pas touchée ;
  - pour FFmpeg (GPL), un lien vers le code source est livré, pas une offre écrite.

### G4 - Installateur FINAL
- Construit seul, sans installateur TEST séparé, depuis le commit `05514c4` et la nouvelle base principale (`CA9E23DE…`).
- Contrôles de la construction :
  - `integrity_check` de l'instantané ok ;
  - bibliothèque : 1 399 / 1 117 / 622 sermons, 560 / 499 / 281 chants, 3 Bibles ;
  - `LICENSE.txt`, `NOTICE.md`, `licenses\` (6 fichiers) et `ffmpeg\LICENSE.txt` présents.
- Base livrée comparée table par table avec la base principale :
  - **contenu identique** pour les sermons, les paragraphes, les numéros imprimés, la Bible, les chants, les sections, les auteurs et les sources ;
  - les deux index sont sains (547 988 lignes).
- Application livrée : version 1.0.14.0 (`1.0.14+05514c4…`). Installateur : version 1.0.14, nom « MessageFlow Media », copyright Josué Kabuya.
- **`E:\MessageFlow Releases\1.0.14\MessageFlowMediaSetup.exe`** :
  - 707 976 466 octets ;
  - SHA-256 `035BD90DC79C22E7A51DD596C7667A8D002E31E5E2B472B468B5D628274A16C0`, aussi noté dans `SHA256.txt`.
- Données de l'utilisateur : le code d'installation n'a pas changé depuis la 1.0.13.
  - L'ancienne bibliothèque est mise de côté (`messageflow-previous.db`) ; MessageFlow y reprend les favoris et l'historique.
  - Les chants d'église et les réglages sont hors des fichiers remplacés.
  - Aucun identifiant de paragraphe n'a été perdu.
  - L'essai d'installation par-dessus une 1.0.13 n'a pas été lancé : tu as demandé de ne rien installer automatiquement. Il est dans ta liste d'essai (partie 2).

### G5 - Validation personnelle
- Liste d'essai détaillée en français : `docs/TEST_FINAL_1.0.14.md`. Elle couvre :
  - l'empreinte du fichier, l'installation et la page de licence ;
  - la mise à jour par-dessus une 1.0.13 (favoris, chants, historique, réglages) ;
  - la recherche, les numéros imprimés (dont 2 des 20 cas retirés), la Bible, les chants, les pages libres et les vidéos ;
  - la télé (Frank EN, Bible SW, titres, grand texte, pages, alignement, écran noir et logo) ;
  - la décision finale.
- L'Explorateur de fichiers est ouvert sur `E:\MessageFlow Releases\1.0.14\MessageFlowMediaSetup.exe`. Rien n'a été installé.
- Branche propre mise à jour : `release/1.0.14-clean` (`f9403dc`, un commit au-dessus du `main` publié, aucune image de sermon). Non envoyée.

## Stabilisation du 22 décembre, après le premier essai de l'installateur FINAL

Point de départ sûr : branche `checkpoint/1.0.14-before-stabilization` (`76635fc`) et copie de l'installateur `035BD90D…` dans `E:\MessageFlow Releases\1.0.14-rollback-035BD90D`.

### H1 - Projection (`2582a4d`)
- Défaut vu par Josué : `Titus 1:7`, le mot « lucre; » coupé en bas.
- Cause : le style de texte de `App.xaml` (`TextFormattingMode=Display`) élargissait les lettres à l'écran. Le moteur mesurait sans ce style : une ligne de plus que prévu, coupée en bas. Les anciens contrôles ne chargeaient pas `App.xaml` et ne pouvaient pas le voir.
- Correction :
  - tous les blocs de texte projetés sont mesurés et dessinés de la même façon (`ProjectionTextDrawing`) ;
  - dernière sécurité : la fenêtre mesure le vrai bloc avant de l'afficher, et réduit la taille s'il dépasse encore.
- Un verset ou une partie de chant n'est jamais coupé en pages, même avec A+. Il passe sous 1/14 de la hauteur s'il le faut (plus petit cas : 1/21, un chant de 11 lignes, sur un écran 1024×768).
- Éditeur de chants : la note « plusieurs pages » devient « beaucoup de mots, texte petit ».
- Contrôle `--real-app`, 4 tailles d'écran, trois langues :
  - avant : 41 668 mises en page, 733 défauts ;
  - après : 42 228 mises en page, **0 coupé, 0 titre coupé, 0 verset ou chant en deux pages, 0 texte changé**.
  - Couvre toutes les parties de chants, les 300 plus longs versets de chaque Bible, et un échantillon des autres versets et des prédications.

### H2 - Recherche dans la prédication (`82cfe3a`)
- Défaut : « king » trouvait « kind » (§3) et « sing » (§11) dans `47-1221`, où « king » n'existe pas.
- Un mot seul de moins de 6 lettres est cherché tel quel, ou avec une terminaison (« kings »). Un mot plus long accepte toujours une faute.
- L'expression exacte passe avant les mots dispersés ; les mots bien écrits passent avant les mots ressemblants ; les guillemets demandent l'expression exacte.
- Le paragraphe choisi ne bouge plus au hasard pendant la frappe.
- Bleu vif et lettres en gras ; la carte montre le passage trouvé ; l'aperçu se place dessus.
- Vitesse dans toute la bibliothèque : 0,1 à 1,2 s, comme avant ; jusqu'à 25 % de plus pour une expression très courante (« word of God »).

### H3 - Tests
- Suite complète : 580 tests. En quatre parties lancées ensemble : 579 réussis et 1 échec, un contrôle de vitesse (121 ms au lieu de 100) dû à la charge. Son groupe, relancé seul : 52 sur 52.
- Vraie application, EN, FR et SW : 12 contrôles, 0 échec, 0 plantage. Un premier passage avait échoué à cause du scénario d'essai lui-même (0 pas demandé), pas de l'application.
- Images de la projection regardées à 1920×1080, 1366×768, 1278×649 et 1024×768 (gardées hors de Git).
- Pas essayé : un vrai deuxième écran ou la télé ; le thème clair à l'écran ; l'installation elle-même.

### H3 bis - Vérification demandée par Josué avant son essai (`8024359`)
- Trois manques trouvés et corrigés :
  - A+ coupait en pages un paragraphe de prédication qui tenait sur un écran ;
  - un passage presque identique placé avant le passage exact n'était pas surligné ;
  - « Occurrence suivante / précédente » repartait de l'ancien résultat, et non du paragraphe où se trouve l'opérateur.
- A+ au maximum et A- au minimum, dans la vraie fenêtre : 35 712 mises en page, 0 défaut.
- Suite complète : 582 tests. Relancés seuls après un premier échec : un test de vitesse (101 ms au lieu de 100, à cause de la charge) et un nouveau test dont le texte était mal choisi. Tous réussis.
- Exception gardée : une page libre trop longue pour un écran a encore des pages.

### H4 - Installateur FINAL (reconstruit après H3 bis)
- `E:\MessageFlow Releases\1.0.14\MessageFlowMediaSetup.exe` : 707 990 385 octets, SHA-256 `85504FA3CD9D45F7B4D3087E2D607129D5E49B80FC7D9289627E2597FA600ECE`.
- Base livrée comparée table par table avec la base principale (`CA9E23DE…`, inchangée) : contenu identique.

### H5 - Dernières étapes avant la publication (22 décembre 2026, après l'essai de Josué sur une télévision HDMI)
- Panneau droit (`03b19c7`) : sur un petit écran, une recherche dans une prédication avec les boutons de page ne laissait presque plus de place au texte (0,8 ligne en 1366x768 à 125 %, avant même ces boutons). Il en reste maintenant au moins 3, et 4 ou plus sur les écrans courants. Mesuré dans la vraie fenêtre : 42 cas, 3 langues, 7 écrans.
- Import : nouveau test avec un vrai fichier PDF et un chant. Quatre PDF d'origine réimportés dans une base vide : mots conservés, signes typographiques simplifiés (limite ancienne, voir `KNOWN_LIMITATIONS.md`).
- Vidéos : 206 contrôles sur 206. Suite complète : 582 sur 582, plus le nouveau test d'import, lancé à part.
- Installateur FINAL reconstruit sur `5561919`. L'application livrée a été essayée à l'écran en EN, FR et SW : 0 échec.
- La branche destinée à GitHub ne contient plus les deux PDF de `database/custom-library`. Ils restent dans l'historique public depuis le 21 août.
- Le disque externe E: a eu des erreurs de lecture à 11 h 20 et le disque C: est plein.

### H6 - Mentions de droits et installateur FINAL reconstruit (22 décembre 2026)
- Josué confirme avoir les autorisations nécessaires pour les contenus, y compris le recueil du Tabernacle Dinanga. Toute la bibliothèque est gardée.
- `NOTICE.md`, `README.md`, notes de version, `docs/PERMISSION_AND_CONTENT_NOTICE.md` et footer du site : la réponse de la Freie Volksmission est rapportée telle quelle, sans affiliation.
- Installateur FINAL reconstruit sur `0c3409e`. Seul changement dans l'application : `NOTICE.md`. L'ancien (`38AA6360…`) est gardé dans `1.0.14-rollback-38AA6360`.
- Contrôles : tests de licence 8 sur 8 ; base livrée identique à la base principale ; application livrée essayée à l'écran en EN, FR et SW (recherche dans une prédication, Bible, chants).
- Un premier passage des chants avait échoué dans les trois langues : l'étape de recherche avait été oubliée dans la commande d'essai. Relancé avec elle : 0 échec.
