# Audit d'exactitude 1.0.13 — Phase 1

14 décembre 2026, branche `fix/1.0.13`. Lecture seule : rien n'a été corrigé.

**But :** vérifier que le texte projeté par MessageFlow est exactement celui des PDF sources.

**Méthode.** Pour chaque source et chaque langue, j'ai tiré 40 documents au hasard (graine fixe 1013). J'ai comparé **chaque paragraphe** de la base au texte que Poppler `pdftotext` extrait du PDF du document. J'ai aussi vérifié la numérotation, puis le titre, la date et le code.

- Script : [`tools/SourceAccuracyAudit/audit_1013.py`](../tools/SourceAccuracyAudit/audit_1013.py), synthèse : `summarize_1013.py`.
- Résultats détaillés, un JSON par document : `E:\Cache\mf\audit-1.0.13\`.
- La base est ouverte en lecture seule (`immutable`). SHA-256 de `database\messageflow.db` avant et après : `7F3307C81FF84814EECAE78E19DE08D7F0A57AE8DB6140AACB0AD21D30544676`, **inchangé**.

## Sources

Les chemins enregistrés dans la base commencent par `D:\`. Les fichiers sont aujourd'hui sur `E:\`.

| Bibliothèque | Dossier source | Documents dans la base |
|---|---|---|
| Frère Branham, anglais | `E:\Br William Marrion Branham\PDF\<année>` | 1 203 |
| Frère Branham, français | `E:\Brother_Branham_French_Sermons` | 384 |
| Frère Branham, kiswahili | `E:\Brother_Branham_kiswahili_sermon` | 622 |
| Frère Frank, anglais (publications) | `E:\Litreture (Bro Frank)` (84) + `database\custom-library\sermons` (1) | 85 |
| Frère Frank, anglais (retransmissions) | `E:\bro frank transcripts\Retransmissions\EN\Retransmissions` | 66 |
| Frère Frank, français (retransmissions et réunions) | `E:\bro frank transcripts\Retransmissions\FR\Retransmissions` et `…\FR\Réunions` | 732 |

À savoir :

- **Les PDF des retransmissions ne sont pas des originaux.** Nous les avons produits nous-mêmes en novembre (`E:\Cache\retr\export.py`) : le texte de l'application « Transcriptions » est imprimé en PDF. La base a été remplie à partir de ce même texte. L'audit prouve donc que la base et ces PDF concordent. Il ne compare pas ces textes à une source indépendante.
- **35 retransmissions sont rangées sous l'auteur « Frère Branham »** : ce sont des prédications de frère Branham retransmises à Krefeld (3 en anglais, 32 en français). Pour l'audit, je les ai comptées avec leur dossier source, donc avec les retransmissions de frère Frank.

## Résultats

Je classe chaque paragraphe dans **une seule** catégorie : la première qui s'applique, dans l'ordre des colonnes ci-dessous.

| Source / langue | Docs | Paragraphes | Identiques (strict) | + typographie seule | Coupure ligne/page dans le PDF | Espaces | Mots différents |
|---|---|---|---|---|---|---|---|
| Branham EN | 40 | 6 908 | 378 (5,5 %) | 5 282 | 863 | 285 | 100 |
| Branham FR | 40 | 9 524 | 226 (2,4 %) | 4 209 | 529 | 4 455 | 105 |
| Branham SW | 40 | 9 053 | 2 322 (25,6 %) | 5 275 | 1 120 | 285 | 51 |
| Frank EN publications | 40 | 4 000 | 1 223 (30,6 %) | 767 | 20 | 1 548 | 442 |
| Frank EN retransmissions | 40 | 6 747 | 6 712 (99,5 %) | 0 | 27 | 8 | 0 |
| Frank FR retransmissions | 40 | 3 871 | 3 769 (97,4 %) | 0 | 92 | 2 | 8 |

Pour le découpage et la numérotation, je compare la base au texte entier du PDF, mot à mot.

| Source / langue | Manquants | Fusionnés | Coupés en deux | Numérotation fausse | En trop |
|---|---|---|---|---|---|
| Branham EN | 0 | 0 | 0 | 0 | 0 |
| Branham FR | 0 | 6 (4 docs) | 101 (6 docs) | **1 475 (5 docs)** | 0 |
| Branham SW | 0 | 0 | 0 | 0 | 3 (1 doc) |
| Frank EN publications | 32 (5 docs) | voir ci-dessous¹ | voir ci-dessous¹ | sans objet² | 8 (1 doc) |
| Frank EN retransmissions | 0 | 0 | 3 (2 docs)³ | 0 | 0 |
| Frank FR retransmissions | 0 | 0 | 10 (6 docs)³ | 0⁴ | 6 (4 docs)⁵ |

1. Ces publications n'ont pas de numéros imprimés, donc le contrôle automatique des fusions ne s'applique pas. Un contrôle direct trouve **108 paragraphes coupés au milieu d'une phrase, dans 32 des 40 documents** (et 286 dans 73 des 85 documents sur toute la bibliothèque). Voir « Défauts réels », point 1.
2. Pas de numéros imprimés : la base numérote les paragraphes dans l'ordre.
3. Un paragraphe du PDF correspond à plusieurs paragraphes de la base. Ce sont les cantiques, stockés ligne par ligne. Ce n'est pas un défaut.
4. Le contrôle signalait 108 paragraphes dans 3 documents. Ce sont de faux positifs : la source recommence elle-même sa numérotation (« 1 Verset 18 », « 2 Verset 19 »…), et la base suit le PDF.
5. Lignes `🎶`, `🎵 𝄞 🎶` : la police du PDF n'a pas ces symboles. Ils sont bien dans le texte d'origine.

Titre, date et code : **aucune erreur trouvée**.

- **Frère Branham :** le code de la base correspond au nom du fichier dans 120 cas sur 120, et la date au code dans 119 sur 120. Le 120ᵉ est SWA50-0100, sans jour connu : la date est vide.
- **Frère Frank :** la date se retrouve dans le PDF ou dans le nom du fichier. Les 18 titres « non trouvés » sont des titres composés par l'import, par exemple « Circular Letter - December 1993 » ou « Réunion de Krefeld - 2015-09-06 ». Ils correspondent bien à l'en-tête du PDF.

## Ce qui n'est pas une erreur de la base

Ce sont des différences de lecture : le texte de la base est le bon.

| Type | Exemples (base / PDF) | Cause |
|---|---|---|
| Coupure de page | `…gathered at Vancouver. One of the most…` / `…Vancouver. 2 THE SPOKEN WORD One of…` (47-1102 §3) ; `…des gens qui…` / `…des LA PERSÉVÉRANCE 5 gens qui…` (FRN63-0113E §24) | En-tête courant et numéro de page lus au milieu du paragraphe |
| Tiret en fin de ligne | `I-I brought` / `I- I brought` (63-0112 §2) ; `Jésus-Christ` / `JésusChrist` (Réunion FR001 §5) | `pdftotext` coupe ou supprime le tiret en fin de ligne |
| Ordre de lecture | `with harrows encumbered` / `with encumbered … harrows` (60-1204M §333) ; `pamoja na mchungaji` / `pamoja Nikasema… na mchu` (SWA56-1125M §1) | Cantiques et lignes en colonnes lus dans le désordre |
| Glyphes illisibles | `don't`, `fulfilled` / `don t`, `ful lled` (Frank 1976-04-22-Krefeld) | La police n'a pas de code pour l'apostrophe ni les ligatures fi, fl, ft |

## Défauts réels de la base

Je les classe du plus grave au moins grave. Chaque défaut est donné avec deux exemples et sa cause probable.

**1. Frère Frank, publications anglaises : paragraphes coupés sur un numéro de page.** Le numéro de page reste collé au texte, et la suite passe au paragraphe suivant.
- `From his hand they then re1` | `ceived food…` (CL-1971-06 §7–8)
- `as was cus6` | `tomary in the past…` (CL-1980-06 §44)
- Cause : numéro de page en bas de page, et mot coupé par la césure, lus comme une fin de paragraphe.
- Étendue : 108 cas dans 32 documents sur 40 ; 286 dans 73 documents sur 85 sur toute la bibliothèque.

**2. Frère Frank : texte manquant ou illisible.** Dans CL-2009-04, certains passages sont imprimés dans une police que `pdftotext` ne sait pas décoder.
- §23 s'arrête à `…rebelled against thee, and` : la suite manque.
- §28 contient `experience% + D F $ $ love` à la place du texte.
- Cause : police à encodage propre. Il faut un autre lecteur, ou une saisie à partir du PDF affiché.
- Étendue : 32 passages manquants dans 5 documents.
- Dans CL-2006-12, 4 paragraphes sont des marques d'imprimeur et pourraient être projetés : `Unbenannt-1. indd, Druckbogen 1 von 2 - Seiten ( 4, 1) 07. 12. 2006 10: 53 Uhr`.

**3. Frère Branham FR : numérotation fausse dans 5 sermons sur 40.** Ce sont les recueils de questions-réponses et « Conduite, ordre et doctrine » : FRN54-0103E, FRN59-1217, FRN59-1219, FRN59-1223, FRN61-0112.
- FRN54-0103E : la base va de 1 à 8, puis de 92 à 332. Le PDF va de 1 à 218.
- FRN59-1219 : le §6 du PDF est le §401 dans la base.
- Dans ces mêmes sermons, 101 paragraphes sont coupés en deux (le §8 du PDF devient §8 + §92), et l'en-tête du livre devient un paragraphe à part entière : `CONDUITE, ORDREETDOCTRINEDEL'ÉGLISE` (8 fois dans FRN54-0103E).
- Cause : la numérotation suit celle du livre anglais, qui est continue, et non celle du PDF français. Ce sont sans doute une partie des 9 documents laissés de côté en octobre.

**4. En-têtes de page restés dans le texte.**
- `…"Ni Nani Huyo?" WAEBRANIA, MLANGOWAPILI 2 57`, et 3 paragraphes `KITABUCHAWAEBRANIA` (SWA57-0825E).
- `Kama ni uponyaji YEHOVA-YIRE 23 wamwili` (SWA61-0312 §143).
- `THE GATE OF HIS ENEMY...?...thing that I…` : le titre est collé au §1 (59-1121 ; aussi 57-1208, SWA54-1231).
- Cause : en-tête courant et numéro de page pris pour du texte.

**5. Nombres de la prédication perdus.**
- `…worshippers. Now, the first one…` au lieu de `…worshippers. 75. Now, the first one…` (59-0628E) : le numéro de la question, imprimé dans le texte, manque.
- `Job And a flower died` au lieu de `Job 14. And…` (55-0605 §31) ; `Waebrania, mlango wa Weka…` au lieu de `…mlango wa 12. Weka…` (SWA54-1231).
- Cause : le nombre a été pris pour un numéro de paragraphe, puis retiré.
- Étendue : environ 88 paragraphes en anglais, surtout dans les questions-réponses, et une dizaine en kiswahili et en français. Ce comptage est approximatif, fait sur les exemples.

**6. Tirets perdus.**
- `…prié pour eux, ils reviennent` au lieu de `…prié pour eux, — ils reviennent` (FRN47-0412 §138).
- `"Amina."Mh.]` au lieu de `"Amina."—Mh.]` (SWA54-1231 §69).
- Cause : tiret en fin de ligne du PDF.
- Étendue : environ 60 paragraphes en français et 15 en kiswahili. Ce comptage est approximatif.
- Autre cas du même genre : `eightyfour` au lieu de `eighty-four` (51-0509 §1).

**7. Espaces modifiés.** Ce sont des choix faits à l'import, pas des erreurs de lecture.
- **Français :** l'espace avant `: ; ? !` est supprimée. `Je lui ai dit: "Permettez-moi` au lieu de `Je lui ai dit : "Permettez-moi` (FRN63-0113E §3). Cela touche 4 455 paragraphes sur 9 524.
- **Anglais :** une espace est ajoutée après les deux-points des références. `Heb 13: 8` au lieu de `Heb 13:8` (CL-1971-06 §1), `Saint John 5: 19` au lieu de `5:19` (51-0509 §35).
- **Mots collés :** `collapsed'fore` au lieu de `collapsed 'fore` (53-0509 §6), `Somuch` au lieu de `So much` (59-0813 §91).

**8. Typographie simplifiée.** Pour frère Branham et les publications de frère Frank, la base écrit `’ “ ” — …` sous la forme `' " " - ...`. Ce choix date des imports d'origine. Les mots ne changent pas, mais le texte n'est pas identique au PDF. Les retransmissions, elles, gardent la typographie d'origine.

## À décider par Josué (avant la phase 2)

- **Points 7 et 8 :** faut-il revenir au texte exact du PDF ? C'est-à-dire l'espace avant `: ? !` en français, pas d'espace dans `13:8`, et les guillemets et tirets typographiques.
- **Corrections :** les points 1 à 6 se corrigent uniquement à partir des PDF. La méthode serait la même qu'en octobre (`tools\ApplySourceCorrections` sur une copie de la base, puis nouvel audit). Mais elles ne font pas partie des phases 2 à 10 du plan : faut-il les ajouter ?
- **CL-2009-04 :** ce document ne peut pas être corrigé sans un autre lecteur de PDF ou une relecture humaine.

PHASE 1 TERMINÉE

---

## Phase 1b : corrections à partir des PDF (14 décembre 2026)

Décision de Josué : oui aux deux points. Seule source : le PDF (`pdftotext`). Aucun mot n'est ajouté, à part un numéro suivi d'un point (« Job 14. », « 75. ») et un tiret perdu. Chaque document est comparé mot à mot à l'ancien texte ; s'il y a une autre différence, il reste inchangé.

- **Sauvegarde :** `E:\Cache\mf\backup\messageflow-1.0.12-before-1b.db`
- **SHA-256 avant :** `7f3307c81ff84814eecae78e19de08d7f0a57ae8db6140aacb0ad21d30544676`
- **SHA-256 après :** `555f7dd81b73588460e772a08a947b746f1fceed1aaa8414824c78abc8bc443d`
- **Contrôles :** `PRAGMA integrity_check` = ok ; FTS `integrity-check` = ok pour `SermonParagraphSearch` et `SermonParagraphsFts` (reconstruits, 535 686 lignes = 535 686 paragraphes). La colonne de recherche ne contient aucun `’ “ ” — …` : taper `' " - ...` retrouve le texte.
- **Outils :** `tools\SourceAccuracyAudit\fix_1013.py` produit les opérations ; `tools\ApplySourceCorrections` vérifie chaque id puis les applique.

### Corrections sur toute la bibliothèque

| Source / langue | Docs corrigés | Typographie | Espaces | Numéros rétablis | Tirets rétablis | Titres courants retirés | Autres |
|---|---|---|---|---|---|---|---|
| Branham EN | 1 202 / 1 203 | 1 388 128 | 6 224 | 492 (81 docs) | 40 | 111 | 12 mots séparés comme le PDF (« Waydownhere » → « Way down here ») |
| Branham FR | 384 / 384 | 734 277 | 74 676 | 464 (49 docs) | 862 | 196 | 25 sermons renumérotés comme le PDF (90 784 → 89 406 paragraphes) |
| Branham SW | 622 / 622 | 407 937 | 4 019 | 515 (85 docs) | 403 | 316 | — |
| Frank EN publications | 84 / 85 | 17 568 | 7 576 | — | 44 | — | 252 mots coupés par un numéro de page recollés (66 docs) ; 4 marques d'imprimeur (CL-2006-12) |
| Retransmissions (798) | 0 | — | — | — | — | — | déjà le texte source exact |

- « Typographie » = caractère remis comme dans le PDF (`’ ‘ “ ” — – …`). « Espaces » = espace remise comme dans le PDF : espace fine avant `: ; ! ?` en français, `13:8` au lieu de `13: 8`, « collapsed ’fore ».
- **Numérotation française (défaut 3) :** 25 sermons suivent maintenant la numérotation imprimée, dont FRN54-0103E (249 → 218), FRN59-1217 (le titre n'est plus le § 1 : 195 → 174), FRN61-0112 (607 → 542) et FRN62-0318 (911 → 466). Contrôle sur chacun : chaque paragraphe commence par les mêmes mots que le paragraphe imprimé sous ce numéro. FRN59-0628E échoue à ce contrôle : il garde sa numérotation, avec les autres corrections.
- **Laissés tels quels :** 64-0205 (mots collés que le contrôle mot à mot n'a pas pu valider). Quand le PDF a un mot que la base n'a pas, ce mot n'a jamais été ajouté : 6 390 cas, à revoir à la main si nécessaire.
- **CL-2009-04 (Id 5878) :** marqué « à vérifier » (`ContentType = NeedsReview`). Il est caché de la recherche, de la liste des sermons, du chercheur de sermon et de la projection. Il reste dans la base. **À vérifier par Josué.**

### Audit refait (même échantillon, graine 1013)

| Groupe | Identiques avant | Identiques après |
|---|---|---|
| Branham EN | 5,5 % | **85,0 %** |
| Branham FR | 2,4 % | **86,1 %** |
| Branham SW | 25,6 % | **85,4 %** |
| Frank EN publications | 30,6 % | **67,5 %** (83,4 % si on compte les ligatures `ﬁ`/`fi` comme identiques) |
| Frank EN retransmissions | 99,5 % | 99,5 % |
| Frank FR retransmissions | 97,4 % | 97,4 % |

Les différences restantes viennent surtout du lecteur PDF : titres courants et numéros de page au milieu du texte (10 à 11 %), traits d'union en fin de ligne (2 %). Numérotation FR : 0 problème (194 avant). Résultats : `E:\Cache\mf\audit-1.0.13-after-1b\summary.txt`.

PHASE 1b TERMINÉE

## Phase 1c — Texte manquant

Source : les PDF seulement. Liste ligne par ligne : `docs/TEXT_ADDED_1.0.13.md`.

- Sauvegarde : `E:\Cache\mf\backup\messageflow-1.0.13-before-1c.db`
- SHA-256 avant : `555f7dd81b73588460e772a08a947b746f1fceed1aaa8414824c78abc8bc443d`
- SHA-256 après : `088916656d56274967fe790da16a4e5a62431fc8e10a76429178e4da0782c507`
- Paragraphes : 535 694 (+8). `integrity_check` ok, les deux index FTS reconstruits, integrity-check ok. CL-2009-04 reste masqué.

| Point | Résultat |
|---|---|
| 1. Sermons tronqués | FRN64-0417 §268–271 ajoutés ; FRN60-0402 et SWA60-0402 : fin du §160 + §161–162 |
| 2. Mots manquants | 39 restaurations (numéros de liste, réponses de l'assemblée, fins de paragraphe, 3 débuts SW) ; 50-0808 « evening, » était déjà présent |
| 3. Tableaux / légende | CL-1992-12 (20 paires + 3), CL-2011-05 (10 lignes), CL-2018-04 (légende, 4 §) : remis dans l'ordre du PDF, aucune lettre ajoutée |
| 4. Nombres « 11, 000 » | 209 corrigés (Frank 187, SW 22) ; 23 EN/FR gardés : le PDF imprime des listes (« 85, 90, 95, 100 ») |
| 5. 64-0205 §4 | séparé comme dans le PDF |
| 6. Recherche dans toute la bibliothèque | 2 293 documents : seuls les 3 sermons du point 1 sont tronqués |

Re-audit (même échantillon, même graine) :

| Source | Après 1b | Après 1c |
|---|---|---|
| Branham EN | 85,0 % | 85,0 % |
| Branham FR | 86,1 % | 86,2 % |
| Branham SW | 85,4 % | 85,4 % |
| Frank EN publications | 67,5 % | 68,3 % |
| Frank EN retransmissions | 99,5 % | 99,5 % |
| Frank FR retransmissions | 97,4 % | 97,4 % |

Les 32 « missing » de Frank EN publications sont du bruit de scan (« if ff tf »), CL-2009-04 (masqué) et une étiquette de graphique : pas du texte. Résultats : `E:\Cache\mf\audit-1.0.13-after-1c\summary.txt`.

PHASE 1c TERMINÉE

## Phase 2: espaces dans les références et chiffres perdus

### Espace après les deux-points (« Tim. 4: 6 »)

Retiré seulement là où le PDF imprime la référence sans espace : **3 espaces**, dans CL-2004-11-12, CL-2005-12 et CL-2006-03-04.

Gardés :
- 594 références, parce que le PDF imprime l'espace. C'est le cas de « Isa. 61: 1-2 » et « Mal. 4: 5-6 » (CL-1992-12).
- 33 références où le PDF va à la ligne à cet endroit.
- 133 cas dans CL-2009-04 : la police de ce PDF est illisible et la lettre reste masquée.

« Heb. 9:28 » et « Tim. 4:6 » étaient déjà sans espace.

### Chiffres perdus dans 5 lettres de Frank

Exemples dans la base : « Lk. 7: 0 » pour « Lk. 7:30 », « Mk. 3 and Lk. 2 » pour « Mk. 13 and Lk. 21 », « (. Cor.:) » pour « (1. Cor. 1:1) ». L'import d'origine avait perdu un chiffre partout : le « 1 », ou le « 3 » dans CL-2005-12. pdfplumber perd ces chiffres de la même manière. pdftotext et PyMuPDF les donnent tous les deux explicitement.

Règle appliquée :
- Un chiffre est remis seulement si pdftotext le donne **et** si PyMuPDF donne les mêmes chiffres au même endroit (les espaces ne comptent pas).
- Le chiffre doit toucher une référence : un chiffre, « : », « - », « ) », un ordinal ou un nom de livre (« 1. John »). Cela exclut les numéros de page.
- Rien d'autre n'est changé : 0 modification de lettre, de ponctuation ou d'espace ailleurs (vérifié sur les 152 paragraphes modifiés).

| Lettre | Paragraphes modifiés | Chiffres remis |
|---|---|---|
| CL-2005-09 | 21 | 55 |
| CL-2005-12 | 31 | 50 |
| CL-2006-03-04 | 22 | 91 |
| CL-2006-12 | 47 | 117 |
| CL-2007-03 | 31 | 84 |
| **Total** | **152** | **397** |

Cas particulier : « (Isa. 14:1) » (CL-2006-12 §59) est donné par les deux extracteurs, mais le numéro de page qui suit diffère entre eux (13 ou 14). Ce chiffre a donc été appliqué à part, après vérification à la main.

Restes et cas non touchés :
- **CL-1999-12 : rien à corriger.** Les trois extracteurs donnent le même texte que la base ; les écarts de comptage étaient des numéros de page et des dates.
- **Phrases non retrouvées.** 68 phrases de ces lettres ne sont pas retrouvées dans le PDF, pour d'autres raisons : petites capitales cassées par la source (« For t Hus s a it H t He Lo r d »), mots collés. Le comptage des chiffres autour de leur début ne montre plus de chiffre manquant, en dehors des numéros de page.
- **Numéro de page dans le texte.** Le « 3 » qui finit CL-2006-12 §59 est un reste du numéro de page « 13 ». Il était déjà dans la base et n'est pas changé ici.

Le résultat est que ces lettres ne sont pas masquées : chaque chiffre remis est donné explicitement par deux extracteurs.

Scripts et fichiers : `E:\Cache\mf\fix-digits\` (`digits4.py`, `corrections-digits.final.jsonl`, `refused.txt`, `unlocated.txt`).

## Phase 2: paragraphes anormaux (découpage selon le PDF)

Règle : le texte reste exactement le même ; seules les limites (et les numéros) des paragraphes changent. Chaque document est vérifié en comparant le texte sans espaces avant et après : identique pour tous. Tous les autres sermons sont inchangés (vérifié ligne par ligne).

Recherche sur toute la bibliothèque (EN, FR, SW, Branham et Frank) : paragraphes de plus de 4 000 caractères, ou contenant un numéro de paragraphe imprimé. **274 paragraphes dans 66 documents.**

### 1. FRN62-0318 « La Parole parlée est la semence originelle » : deux documents

Le PDF imprime deux parties ; la partie 2 a son propre titre (« … 2 ») et sa numérotation repart à 1 (le paragraphe 1 n'est pas numéroté, le suivant est « 2 »). La base avait la partie 1 (§1–402) puis toute la partie 2 dans un seul §403.

Choix, d'après le PDF : **deux documents**, comme deux sermons du même jour.
- Sermons.Id 5635 « La Parole Parlée Est la Semence Originelle (Partie 1) », §1–403.
- Sermons.Id 6708 « La Parole Parlée Est la Semence Originelle (Partie 2) », code FRN62-0318-2, même source PDF (`#partie-2`), §1–466. Les numéros sont ceux du PDF.
- Le §403 de la partie 1 finissait par le titre courant du PDF « L A PAROLEPARLÉEESTLA SEMENCEORIGINELLE 2 » (habillage de page, comme en phase 1b). Retiré avec l'accord de Josué ; rien d'autre n'a changé dans ce paragraphe.
- Dans 6 paragraphes de la partie 2 (§190, 191, 201, 214, 217, 360), le numéro imprimé était resté dans le texte stocké ; il ouvre maintenant son paragraphe au lieu de finir le précédent.

### 2. FRN59-0628E « Questions et réponses » : renuméroté

La base avait 237 paragraphes numérotés jusqu'à 589 (numéros de page du livre). Maintenant : 199 paragraphes, §1–199, comme le PDF. Le §171 (7 185 caractères) est un seul paragraphe imprimé, pages 36 à 39 du PDF.

### 3. Quatorze documents sans numéro imprimé : découpés sur les retraits du PDF

Le PDF de ces documents n'imprime aucun numéro de paragraphe ; la base avait un paragraphe par page. Découpage sur les retraits du PDF : une ligne de texte décalée d'environ 18 pt depuis la marge du document, précédée d'un espace plus grand que l'interligne. Les blocs de citation biblique (retrait de 28 pt et plus) restent dans leur paragraphe, comme dans les livres numérotés. Numérotation 1, 2, 3… dans l'ordre.

| Document | Avant | Après | Plus long (caractères) |
|---|---|---|---|
| FRN59-0419A | 24 | 411 | 1 319 |
| FRN60-0515M | 16 | 209 | 1 418 |
| SWA59-0419A | 24 | 410 | 1 238 |
| SWA60-0515M | 17 | 208 | 1 253 |
| SWA60-0925 | 12 | 140 | 1 867 |
| SWA62-0311 | 31 | 422 | 1 548 |
| SWA62-1104M | 25 | 275 | 1 916 |
| SWA62-1230E | 30 | 394 | 1 290 |
| SWA62-1230M | 28 | 439 | 1 570 |
| SWA63-0714M | 25 | 305 | 2 405 |
| SWA65-0829 | 15 | 162 | 1 143 |
| 63-1201X | 1 | 16 | 568 |
| 65-0116X | 1 | 20 | 736 |
| 65-0220X | 1 | 16 | 769 |

Les retraits sont nets dans les 14 documents : aucun n'a été laissé tel quel. Deux débuts du PDF ne sont pas coupés et restent dans le paragraphe précédent : « — Oui.” » (FRN60-0515M, page 22, trop court pour être retrouvé sans ambiguïté) et l'élément de liste « 1 Siri ya Ufalme wa Mbinguni » (SWA62-1230E, page 30, le « 1 » n'est pas dans le texte stocké).

### 4. Conformes au PDF : rien à changer

Il reste 55 paragraphes de plus de 4 000 caractères, dans 51 documents (31 EN, 10 FR, 10 SW, tous Branham). Dans chacun, le PDF n'imprime aucun numéro à l'intérieur du paragraphe : c'est un long passage non numéroté (introduction, ligne de prière) ou un long paragraphe imprimé. Les numéros de la base suivent ceux du PDF. Le plus long : SWA64-0401 (23 316 caractères), 56-0611 §44 (21 850), 64-0401 (21 464).

Numéro imprimé à l'intérieur d'un paragraphe : un seul cas, EF-1981-05-27-KREFELD FR098 §8. Ce ne sont pas des numéros de paragraphe mais les numéros de versets de 2 Timothée 3:5-15 cités dans un seul paragraphe imprimé (« 4 ») du PDF : rien à changer.

Scripts et fichiers : `E:\Cache\mf\fix-split\` (`resplit.py`, `resplit_indent.py`, `corrections-split.jsonl`, `corrections-indent.jsonl`, `indent\*.json`). Sauvegardes : `E:\Cache\mf\backup\messageflow-1.0.13-before-split.db`, `…-before-indent.db`.

### Chant « Christ Returneth », diapositive 3

Texte tapé sans espaces dans la source ; remplacé, avec l'accord de Josué, par le refrain identique des diapositives 7 et 9 du même fichier. Détails et liste des mots collés : `docs/SONG_SOURCE_ISSUES.md`.
