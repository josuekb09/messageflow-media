# Avancement 1.0.13

## Phase 2 — Projection

- Une seule règle de taille (base selon la hauteur de l'écran, réduite jusqu'au minimum lisible, puis pages) ; tailles S/M/L/XL mémorisées.
- Contrôle de toute la bibliothèque : 90 207 éléments, 3 écrans, 0 débordement, 0 mot coupé, 0 texte modifié. Seul échec : « Christ Returneth » diapositive 3, corrigé de deux façons (le moteur va à la ligne après une ponctuation interne, sans changer un caractère ; refrain identique des diapositives 7 et 9). Aucun autre mot collé de plus de 25 lettres dans les chants.
- Paragraphes redécoupés selon le PDF, texte identique : FRN62-0318 en Partie 1 / Partie 2, FRN59-0628E renuméroté, 14 documents sans numéros découpés sur les retraits. Titre courant retiré à la fin de FRN62-0318 Partie 1 §403.
- Index reconstruit, intégrité ok, base copiée dans `database\`. Nouveau contrôle des éléments touchés (4 504) : PASS.
- Tests : 291 réussis. Détails : `docs/PROJECTION_1.0.13.md`, `docs/ACCURACY_AUDIT_1.0.13.md`, `docs/SONG_SOURCE_ISSUES.md`.

PHASE 2 TERMINÉE 🏆

## Phase 3 — Recherche dans les prédications

- Barre principale : liste des prédications qui contiennent la phrase (fautes de frappe, mot manquant, accents, nombres en lettres ou en chiffres), mots dans l'ordre d'abord ; titre, date, nombre de résultats, un extrait où seule la phrase est surlignée. Branham et Frank séparés ; EN/FR/SW.
- Deuxième barre dans la prédication ouverte : les paragraphes exacts (« 3 résultats : §12, §45, §88 ») ; un numéro va au paragraphe ; Entrée projette ; flèches suivant/précédent ; le paragraphe suivant est visible à l'avance ; rien ne change sur l'écran de l'église avant Entrée.
- 30 phrases réelles de la base (10 par langue) : la bonne prédication 29 fois 1re, 1 fois 3e ; le bon paragraphe en premier dans les 30 cas.
- Tests : tous réussis. Détails : `docs/SEARCH_1.0.13.md`.

PHASE 3 TERMINÉE 🏆

## Phase 4 — Recherche dans la Bible

- Puces « Toute la Bible / Ancien Testament / Nouveau Testament » retirées. Au-dessus de la barre : « Chercher dans 1 Samuel », « Chercher dans 1 Samuel 1 » selon le livre ou le chapitre ouvert, sinon « Chercher dans toute la Bible ». Revenir à la liste des livres remet toute la Bible. Les puces Livre / Chapitre restent pour passer du chapitre au livre entier.
- Même moteur que les prédications : une phrase de deux mots ou plus classe d'abord les versets qui la contiennent (fautes de frappe, mot manquant, mots dans l'ordre d'abord). Résultats groupés par chapitre ; un clic ouvre le chapitre au verset ; Entrée projette ; flèches verset suivant/précédent.
- 10 versets réels par traduction (EN, FR, SW), cherchés dans toute la Bible puis dans leur livre : 59 recherches sur 60 donnent le verset 1er, 1 fois 2e (« capmèrent dans les plaines de Moab »). Les 30 phrases connues de la 1.0.12 restent dans le top 3, sous 300 ms.
- Tests : 294 réussis. Les tests chronométrés sur la bibliothèque tournent maintenant l'un après l'autre (ils échouaient de temps en temps à 110–140 ms au lieu de 100 ms quand ils tournaient en même temps que les autres).

PHASE 4 TERMINÉE 🏆

## Phase 5 — Simplifier

- Une seule langue (menus + prédications, Bible, chants), choisie dans **Réglages** (bouton en bas à droite, que le clavier n'atteint pas). Les deux listes Menus / Contenu, la liste S/M/L/XL et la case « thème clair » ne sont plus dans la barre : les flèches pendant le culte ne peuvent plus rien changer. A- / Ajuster / A+ restent.
- **Réglages** pour l'opérateur : langue, écran du projecteur (+ tester), logo (choisir / retirer), taille par défaut S/M/L/XL, thème (clair + éditeur de thèmes).
- **Administration** (import de la bibliothèque, sources, Bible, sauvegardes, réparations, nettoyage) : depuis Réglages ou Ctrl+Maj+A, toujours derrière un code de 4 à 8 chiffres. Au premier accès, Josué choisit le code ; « Changer le code » dans l'administration. Seule une empreinte salée (PBKDF2) est gardée dans `admin-pin.txt`, jamais le code. Les outils d'import ne sont plus visibles ailleurs.
- Textes EN/FR/SW ajoutés.
- Le « blocage » de la première série de tests venait du manque de mémoire (moins de 500 Mo libres), pas d'un test : relancée avec le diagnostic de blocage, la série passe en 3 min 40 s. Garde-fous ajoutés quand même : chaque test d'interface (STA) a une limite de 2 min, et la fenêtre du code peut répondre sans s'ouvrir dans les tests. Aucun test n'ouvre de fenêtre modale.
- `tools/OperatorScenarios` utilise les nouveaux contrôles : langue lue sur le bouton Réglages et changée dans la fenêtre Réglages, nouvelle étape « Ctrl+Maj+A demande le code, Échap ne l'ouvre pas ».
- Tests : 306 réussis.

PHASE 5 TERMINÉE 🏆

## Phase 6 — Colonne « Déjà projeté »

- Petite liste sous l'aperçu (panneau de droite), pas de nouvel onglet. Chaque projection s'ajoute en haut avec l'heure : « Jean 3:16 LSG », « Frère Branham — titre §45 », « Amazing Grace Couplet 2 » (un chant = une ligne qui retient la dernière partie projetée). Projeter à nouveau la même chose remonte la ligne, sans doublon.
- Clic : la ligne s'ouvre dans l'aperçu (bon onglet, verset / paragraphe / partie de chant sélectionnés), l'écran de l'église ne change pas. Si la prédication est encore ouverte, le paragraphe y est sélectionné et les flèches continuent depuis lui. Entrée : projette à nouveau.
- Étoile : la ligne reste en haut, au-dessus des plus récentes ; retirer l'étoile la remet à sa place par heure.
- Culte du jour seulement : la liste est gardée si MessageFlow redémarre le même jour (`projected-today.json`), vide le lendemain (même si l'application est restée ouverte la nuit). 150 lignes au plus, plus les lignes épinglées.
- Textes EN/FR/SW.
- Tests : 314 réussis (ordre, doublons, chant, étoile, redémarrage, lendemain, fichier abîmé, un clic ne projette rien).

PHASE 6 TERMINÉE 🏆

## Phase 7 — Vidéo

- MediaElement remplacé par LibVLC (64 bits seulement). Les images sont décodées en mémoire et affichées comme une image WPF : écran noir, logo, thèmes et aperçu fonctionnent par-dessus.
- Décodée une seule fois : choisir une vidéo la précharge (première image en mémoire, en pause, sans son) avec le témoin **« Prête »** (orange « Chargement… » avant). L'opérateur voit une image fixe renouvelée chaque seconde, position / durée, lecture / pause / déplacement / volume / boucle. « Projeter » donne le même décodeur au projecteur, qui joue avec le son. L'écran de l'église ne change qu'une fois la première image prête : **pas de départ noir**.
- Décodage matériel d'abord, logiciel automatiquement si le matériel échoue, ne donne rien en 4 s, ou donne des blocs verts.
- Fichier cassé : message clair, le projecteur revient à la page précédente (texte ou image) ou à la bibliothèque.
- **« Optimiser la vidéo »** pour les fichiers difficiles (HEVC iPhone, 4K, 60 i/s, gros débit) : copie H.264 1080p 30 i/s avec progression et Annuler, l'original n'est jamais modifié. Utilise ffmpeg, livré par l'installateur dans `ffmpeg\` (programme séparé, licence GPL notée dans NOTICE.md).
- Contrôle réel (`tools/VideoCheck`) : 206 contrôles réussis sur des clips générés (H.264 1080p30, HEVC 10 bits 1080p60 type iPhone, 4K60 60 Mbit/s, portrait, rotation 90°, fichier aléatoire, fichier tronqué), en matériel et en logiciel, avant et après optimisation : aucun bloc vert ou gris, image WPF identique au pixel près. `test-videos\` absent, mais une vraie vidéo de téléphone a été trouvée à côté des photos du recueil (WhatsApp, 464x832 en portrait) : prête en 0,1 s, image nette, à l'endroit, bonnes couleurs, identique en matériel et en logiciel. Une vidéo HEVC originale d'iPhone reste à essayer pendant le test sur la télé.
- Textes EN/FR/SW. Tests : 341 réussis. Détails : `docs/VIDEO_1.0.13.md`.

PHASE 7 TERMINÉE 🏆

## Phase 8 — The Christian Hymnal

- 203 chants importés du PDF, mot pour mot (64 n'existe pas, 113 à 130 absents exprès). 153 ont un refrain, répété après chaque couplet. Recherche par numéro (`25`), titre et paroles.
- Tonalité : 159 lues sur les photos, montrées à l'opérateur seulement, jamais projetées. 2 incertaines (66, 90), 3 sans tonalité imprimée (59, 63, 215), 39 chants non photographiés.
- Livre et PDF diffèrent sur 6 chants (18, 57, 67, 167, 171, 180) : rien n'a été changé, à trancher dans `docs/HYMNAL_REVIEW.md`.
- Projection : chants numérotés du recueil et des autres recueils sur 3 écrans, 10 302 mesures, 0 débordement, 0 mot coupé, 0 texte modifié.
- Disque E: débranché pendant la phase : aucun fichier perdu. La base de référence était intacte (SHA-256 `44fddc4a19cc8f623b52dfd6bdc9e56f3e05c93bcf79ff7f6f9756dd7eb815d2`, integrity_check ok). L'erreur « malformed » d'un test n'est pas revenue.
- Nouvelle base avec le recueil : SHA-256 `99bc60c19993a6679245201702b9f4d0f7a42ecc35987c1afc079831d6ebd435`, integrity_check et les 2 index FTS ok. L'ancienne est gardée : `E:\Cache\mf\backup\messageflow-1.0.13-before-hymnal.db`.
- Tests : 344 réussis.

PHASE 8 TERMINÉE 🏆

## Phase 9 — Répétition (en attente du test de Josué)

- Installateur de test : `E:\MessageFlow Releases\1.0.13-beta\MessageFlowMediaSetup.exe` (697 Mo, SHA-256 `53269b64b46856cfccc786889ada980461286c0ca05780aaae56c817b03dd801`). Il installe « MessageFlow TEST » à côté de la version de l'église, sans la toucher.
- **Défaut grave trouvé et corrigé** : depuis la phase 7, la fenêtre principale ne s'ouvrait plus (liaison de la barre « Optimiser la vidéo »). Les tests unitaires ne l'ouvraient pas ; un test contrôle maintenant toutes les liaisons de ce type.
- Corrigé aussi : à 150 % d'agrandissement, la fenêtre de départ cachait le bouton « Réglages » ; elle s'ouvre alors en plein écran.
- Contrôle réel sur deux écrans : français 34 étapes sur 35 ; anglais 24 réussies sur 27 jouées, arrêté parce que le PC était utilisé (2 échecs vidéo causés par une autre fenêtre, 1 délai dépassé à l'ouverture d'une prédication, les suivantes se sont ouvertes) ; **kiswahili non joué sur la vraie fenêtre**, à faire pendant le test sur la télé.
- Connu, sans gravité : dans la Bible, après un clic sur la puce « Livre » quand le livre est tapé dans la recherche, la puce disparaît ; la recherche reste bien dans ce livre.
- Tests : 345. Au dernier passage complet, 344 réussis ; le test chronométré de la Bible (limite 300 ms) a dépassé pendant que le PC était occupé, puis a réussi rejoué seul.
- Checklist : `docs/TEST_TV_1.0.13.md`.

### Recueil : décisions de Josué (17 décembre 2026)

- Le livre imprimé est la vraie source. 57, 67, 167, 171 et 180 suivent le livre ; 18 garde « thrones » ; tonalités 66 et 90 vides.
- Comparaison avant / après : seuls ces 5 chants ont changé. Les 6 chants revus à l'écran : 0 débordement, 0 mot coupé.
- Nouvelle base : SHA-256 `fd05bd1ca28e770d5e4aea201762a641aef74cb68818db92f08583d5b4b1e86c`, integrity_check et les 2 index FTS ok. L'ancienne : `E:\Cache\mf\backup\messageflow-1.0.13-before-book-corrections.db`.
- L'installateur de test a été reconstruit ensuite avec ces 5 chants (voir ci-dessous).
- Tests : 345 réussis.

### Recherche : mots élidés des chants, et nouvel installateur de test (17 décembre 2026)

- `PoeticElision` (dans `SongTextNormalizer`, index et requête) : « suffering » trouve « suff'ring », « over » « o'er », « every » « ev'ry », « heaven » « heav'n »… La forme imprimée marche aussi, même pendant la frappe. Possessifs, contractions, français et kiswahili inchangés.
- `tools/ReindexSongSearch` : 295 passages réindexés sur 8 869. 24 tables comparées : seule la colonne de recherche a changé. Base : SHA-256 `75afe0b289e13eec673d483e1614cc951bd85f938d0c71f989984669f196a76a`. L'ancienne : `E:\Cache\mf\backup\messageflow-1.0.13-before-reindex.db`.
- Après tout import de chants fait avec une ancienne version de la normalisation, relancer `ReindexSongSearch` ; un test le vérifie.
- Tests : 392 réussis.
- Installateur de test : 696 774 721 octets, SHA-256 `7750e38d46c64bd00ae0143489807e30b29dda37654a8bc57c4ca7dce3bb1424`. Installé et ouvert : « emblem of suffering » donne le 167 en premier ; 180 en 3 couplets. Contenu identique à la base de référence, sauf favoris et historique, retirés exprès.

### Audit final (17 décembre 2026, au soir)

**Contrôlé**
- 201 boutons, menus et raccourcis, actionnés dans la vraie fenêtre. OK : 200 en anglais, 158 en français, 199 en kiswahili (plus la liste des traductions de la Bible, masquée exprès). Détail : `docs/BUTTON_AUDIT_1.0.13.md`.
- Tests automatiques : 411 réussis sur 411.
- Installateur : installé une fois, l'application s'ouvre sans erreur, base intègre, puis désinstallée.
- Aucun texte de prédication, de Bible ou de chant modifié : la base est la même (SHA-256 `75afe0b2…`).

**Corrigé**
- **Écran noir** à la première projection après « Tester le projecteur ».
- Prédication longue lente à ouvrir : entre 0,07 et 0,35 s en kiswahili (avant : 2,8 à 4,7 s pour SWA62-0318). En anglais, une ouverture à 1,1 s ce soir ; en français, 0,15 s pour FRN63-0728.
- Puce « Livre » de la Bible qui disparaissait.
- « Retour » gris après la Bible ou les Chants ; A- sans effet visible sur un long texte ; boutons coupés à 150 % ; « Déjà projeté » absent en kiswahili sur un petit écran ; « Projeter » sans effet dans Favoris et Historique quand une autre prédication est ouverte ; restauration sans message ; dossier de sauvegarde gris.
- Retirés : « Nettoyage avancé » dans l'administration et F11 sur le projecteur.

**PAS vérifié**
- Le scénario complet **sur deux écrans** avec cette version : aucune des trois langues. C'est le test de Josué sur la télé.
- **Favoris > Projeter (paragraphe)** en français et en kiswahili : l'outil ne trouve pas le bouton, pourtant visible. Cause non prouvée.
- En français : l'historique et presque toute l'administration (erreur de l'outil). Les mêmes boutons sont OK en anglais et en kiswahili.
- « Retour » après la Bible : contrôlé par un test automatique, pas dans la vraie fenêtre.
- L'audit a tourné sur une copie de test, pas sur la version installée, et surtout avec un seul écran.
- Encore en anglais dans les menus FR et SW : les lignes du rapport « Vérifier les données » et quelques valeurs par défaut de l'import d'une Bible.
- Une vidéo HEVC d'origine d'iPhone, et les tonalités des chants 66 et 90.

**Incidents pendant l'audit :** l'après-midi, au moins un clic de l'outil est tombé dans la zone de réponse de WhatsApp ; vers 19 h 10, « 64-0401 » a été tapé dans Netflix. Aucun signe de message envoyé. L'outil ne tape plus rien hors de MessageFlow.

**Installateur de test :** `E:\MessageFlow Releases\1.0.13-beta\MessageFlowMediaSetup.exe`, 696 785 394 octets, SHA-256 `a184c24f47264f7c5eb2823811170484aae4d1b977e232acc723b06a4571bca6`. Il remplace celui de 13 h 12.

PRÊT POUR TON TEST SUR LA TÉLÉ

## Plan final (docs/PLAN_FINAL_1.0.13.md)

### F1 — Un seul logo partout (17 décembre 2026)

- Le logo de Josué (M blanc sur carré bleu arrondi) est dans `assets\logo\messageflow.svg`. L'icône (16 à 256 px) et les images PNG sont dessinées à partir des mêmes mesures par `tools\Brand\make_logo.py`.
- Remplacé : barre de titre, barre des tâches, icône du programme, en-tête, écran de démarrage, installateur (icône et images des pages). Les raccourcis prennent l'icône du programme. Les anciens fichiers jaunes et bleus sont supprimés.
- Il n'y a pas de fenêtre « À propos » dans l'application.
- Vérifié sur photo dans la vraie application : démarrage, barre de titre, en-tête, barre des tâches. À 16 px, le M reste net. L'installateur avec le nouveau logo sera regardé en F7.
- Site : même logo et même favicon préparés sur la branche locale `release-site-1.0.13` (pas fusionnée, pas envoyée, site pas reconstruit).
- Tests : 413 sur 413.

PHASE F1 TERMINÉE 🏆

### F2 — Chercher une phrase dans un livre ou un chapitre (17 décembre 2026)

- Une référence dans la case de la Bible fait apparaître le bouton « Chercher une phrase dans 1 Samuel 2 ». « 1 Thessaloniciens » = tout le livre, « 1 Thessaloniciens 4 » = le chapitre 4, « 1 Samuel 2:7 » = tout le chapitre 2.
- Le bouton ouvre une deuxième case, curseur dedans, avec « Dans 1 Samuel 2 » et un ×. Elle lit tous les versets du livre ou du chapitre et rien d'autre : fautes de frappe acceptées, mots dans l'ordre d'abord, seuls les mots trouvés sont surlignés. Un clic montre le verset, « Projeter » le projette, la liste reste. Échap vide la case, puis la ferme.
- La case normale a une loupe, un texte gris et un × pour effacer.
- Les puces Livre / Chapitre et la ligne « Chercher dans… » sont retirées. **Changement :** la case normale cherche maintenant toujours dans toute la Bible, même quand un chapitre est ouvert (« Jean lumière » cherche toujours dans Jean).
- Vérifié dans la vraie fenêtre : 8 contrôles en EN, FR et SW, tous bons.
- Tests : 438 sur 438.

PHASE F2 TERMINÉE 🏆

### F3 — « Déjà projeté » sans manger l'écran (17 décembre 2026)

- Chaque ligne projetée aujourd'hui porte un petit « ✓ 21:32 » gris : prédications, paragraphes, versets, chants et cantiques, favoris. Une prédication montre l'heure de son dernier paragraphe projeté.
- Le panneau est une ligne fine « Déjà projeté · 5 ▾ », fermée d'office sur un petit écran. Ouvert ou fermé, le choix est retenu.
- Ouvert, une poignée permet de changer sa hauteur, retenue aussi. Sur un très petit écran, les boutons du bas défilent. L'étoile reste.
- Vérifié dans la vraie fenêtre : coches et panneau en EN, FR et SW ; la poignée en EN seulement (en FR et SW la liste était déjà à sa hauteur maximale, retenue de l'essai anglais).
- Limite : la liste garde 150 projections par jour ; les plus anciennes perdent leur coche.

PHASE F3 TERMINÉE 🏆

### F4 — Vidéos fluides (17 décembre 2026)

Mesures en plein écran sur ce PC (Intel i5-8265U, UHD 620), 10 s par vidéo :

| Vidéo | Images manquantes avant | Après | De « Projeter » à la première image, avant → après |
|---|---|---|---|
| Type iPhone 4K HDR (HEVC 10 bits, 50 Mbit/s) | 88 % | **0 %** | 399 → 64 ms |
| 4K à 60 i/s (H.264, 90 Mbit/s) | 91 % | **0 %** | 401 → 42 ms |
| Type iPhone 1080p à 60 i/s (HEVC) | 66 % | **0 %** | 50 → 49 ms |
| H.264 1080p simple | 0,5 % | 0 à 2,5 % sur 8 essais, 8,5 % sur un autre | 50 → 48 ms |
| H.264 1080p pendant qu'une autre vidéo se convertit | – | 3,6 % | 11 ms |

- À l'ajout d'une vidéo lourde (HEVC, 4K, gros débit), une copie H.264 1080p se prépare toute seule en arrière-plan, avec barre de progression et Annuler. L'original est gardé intact ; c'est la copie qui est projetée. 15 s de 4K demandent 15 à 29 s.
- La conversion se met en pause pendant qu'une vidéo joue, et s'arrête avec MessageFlow, même après un plantage.
- Les grosses vidéos sont recopiées sans figer la fenêtre.
- Les couleurs HDR des iPhone sont ramenées à un écran normal.
- Cache de lecture de 1,5 s, fondu de 0,3 s depuis l'image précédente, un seul décodage (déjà en place), aperçu en image fixe.
- Le journal note pour chaque vidéo projetée : délai de la première image, images reçues, perdues et dessinées. Utile pour le test sur la télé.
- Une vidéo 1080p H.264 à 50 ou 60 i/s n'est pas convertie d'office ; le bouton « Optimiser » reste proposé.
- Vérifié dans la vraie fenêtre en EN, FR et SW (11 contrôles chacune).
- **Pas vérifié** : une vraie vidéo d'iPhone (aucune sur ce PC, fichiers équivalents fabriqués) et le vrai projecteur (un seul écran branché). À faire au test télé. Si l'on projette la vidéo lourde AVANT la fin de la conversion, elle saccade encore.

PHASE F4 TERMINÉE 🏆

### F5 — Éditeur de chants (18 décembre 2026)

- Onglet Chants : « Tous les chants / Chants de l'église », boutons Nouveau chant, Modifier, Importer…, Exporter tout…. Les chants de l'église sortent dans la même recherche que les autres (accents, majuscules, ponctuation ignorés).
- Éditeur : titre, langue, tonalité, auteur ; diapositives Couplet / Refrain / Pont (ajouter, dupliquer, supprimer, ▲▼, glisser) ; « Refrain après chaque couplet » ; « Coller toutes les paroles » coupe aux lignes vides sans changer un mot.
- Taille, gras, italique, alignement, couleur, fond (couleur, dégradé, thème, image), « Appliquer à toutes les diapositives ». L'aperçu utilise le moteur du projecteur : écart mesuré 1,2 sur 255.
- « Projeter cette diapositive » marche avant d'enregistrer. L'éditeur reste à côté de la fenêtre principale : on peut toujours masquer l'écran ou projeter autre chose.
- Les chants sont dans une base à part, `%LOCALAPPDATA%\MessageFlow\user\church_songs.db`, avec une copie par semaine (8 gardées). Rien ne part sur Internet.
- Tout le monde crée et modifie ; supprimer un chant demande le code PIN et une confirmation.
- Fichier `.mfsong` pour un autre PC, avec les fonds personnels. Un chant déjà présent n'est jamais remplacé.
- Les parties des chants de la bibliothèque (« Couplet », « Chorus », « Slide ») s'affichent maintenant dans la langue des menus ; le mot anglais en double a disparu.
- Défaut trouvé et corrigé : le glisser-déposer de Windows pouvait figer tout le programme ; il est remplacé par un déplacement direct.
- Vérifié dans la vraie fenêtre, 33 contrôles par langue : FR tout bon ; EN tout bon sauf un clic de l'outil tombé pendant un rafraîchissement (le même contrôle est bon en FR et SW) ; SW tout bon sauf « Italique », où l'image a changé de 0,12 pour un seuil de 0,15 (petit texte : seuil de l'outil, l'italique se voit sur la capture).
- dotnet test : 469 sur 470 ; le test rouge listait les fichiers qui lisent la tonalité, il a été adapté et passe.
- Le test automatique « mise à jour par-dessus, les chants restent » (`tools/Installer/test-update-keeps-songs.ps1`) est écrit ; il tourne avec l'installateur en F7.

PHASE F5 TERMINÉE 🏆

### F6 — Stabilité (18 décembre 2026)

- **Contrôle au démarrage** : en quelques millisecondes, MessageFlow vérifie que la bibliothèque est bien une base, qu'elle est entière (une copie arrêtée en route est le cas le plus courant) et que les livres se lisent. Si elle manque ou est abîmée : un message clair dans la langue de l'opérateur (« relancez l'installateur, vos réglages, favoris et chants sont gardés ») au lieu d'une erreur technique. La lecture complète des 1,7 Go reste dans Administration > Vérifier la bibliothèque (trop lente pour chaque démarrage sur un disque USB).
- **Projecteur** : la barre d'état dit au démarrage « Projecteur prêt : Écran 2 » ou « Aucun projecteur trouvé… branchez-le, MessageFlow le trouvera tout seul ».
- **Reprise après plantage** : MessageFlow note toutes les 2 s l'onglet et l'élément dans l'aperçu ; après une fermeture anormale (plantage, coupure de courant), il rouvre au même endroit et le dit. Rien n'est projeté tout seul : Entrée le projette.
- **Favoris et historique gardés à la mise à jour** : ils vivent dans la bibliothèque, que l'installateur remplace. L'installateur met maintenant l'ancienne bibliothèque de côté ; au premier démarrage MessageFlow reprend favoris, versets favoris et historique (par les mots du paragraphe, sinon par son numéro), puis la supprime. Sans elle (réinstallation), il les reprend de la dernière copie. Seules ces trois tables sont écrites ; aucun texte n'est touché.
- **Copies de sécurité** : chaque semaine, un petit fichier zip avec les réglages, favoris, historique et chants de l'église (8 gardés), dans `%LOCALAPPDATA%\MessageFlow\user\backups`. Administration > « Remettre une copie… » ajoute ce qui manque (sans rien supprimer) et reprend les réglages (pas le code PIN). Un fichier de chants abîmé est mis de côté et remplacé par la dernière bonne copie.
- **F1** : page de tous les raccourcis, en EN/FR/SW, depuis la fenêtre principale, l'éditeur de chants et Réglages > « Raccourcis clavier (F1) ».
- **Mise à jour pendant une projection** : MessageFlow ne cherche jamais de mise à jour sur Internet et n'a aucune fenêtre de mise à jour ; un test le garantit.
- Corrigé aussi : les listes ne clignotent plus en blanc au démarrage ; plus d'anglais dans le rapport « Vérifier la bibliothèque », les messages de démarrage, « Bibliothèque locale », « Lettre circulaire » et la description par défaut de l'import de Bible. Deux fichiers de test oubliés dans le code (`FreePages/fr`, `FreePages/logo-test.png`) retirés.
- Vérifié dans la vraie fenêtre : F1, bouton d'aide, Remettre une copie, dossier des copies, reprise après plantage : tout bon en EN et SW. En FR, tout bon sauf le message de reprise, que l'outil n'a pas pu lire dans ses 3 passages (il cherchait la mauvaise case, puis le message était écrasé : défaut réel corrigé ensuite) ; la capture montre la reprise correcte (onglet Bible, verset dans l'aperçu, rien projeté). Administration complète revue en EN, FR et SW.
- dotnet test : 483 sur 483 (13 nouveaux tests).
- **Pas vérifié** : un vrai projecteur branché (un seul écran ici) et une vraie mise à jour par-dessus 1.0.12 (prévue à l'étape finale avec le vrai installateur).

PHASE F6 TERMINÉE 🏆

### F7 — Contrôle de non-régression et installateur de test (18 décembre 2026)

- Parcours principal dans la vraie fenêtre, une fois par langue (prédications, Bible, recherche dans un livre, chants, Déjà projeté, panneau, favoris, historique, page libre, vidéo) : 103 contrôles bons sur 104 en EN, FR et SW. Le seul échec est le même partout : Favoris > « Projeter » (paragraphe), que l'outil ne trouve pas parce que Windows déclare ce bouton « hors écran » alors qu'il est visible sur la capture. Ajouté en « À vérifier absolument » au test télé.
- Écrans F5 (éditeur) et F6 (aide, copies, reprise) : vérifiés dans leur phase, en EN, FR et SW.
- dotnet test : 483 sur 483, sur le code final (aucun changement de code depuis, sauf le numéro de version du manifeste).
- Base : la bibliothèque livrée et la base de référence ont le même SHA-256 `75afe0b2…196a76a` (référence inchangée) ; intégrité « ok » ; les deux index plein texte « ok ».
- Version 1.0.13 aussi dans `app.manifest` (il disait encore 1.0.8.0) et dans l'ancien script `tools\Installer\MessageFlowMedia.iss`.
- Installateur de test : `E:\MessageFlow Releases\1.0.13-beta\MessageFlowMediaSetup.exe`, **696 947 989 octets**, SHA-256 **`70E991CAF74126525F322851B2E9C365F5CCF9531E904CC66404A68035B14B95`**. L'ancien est rangé dans `old-2026-12-17`.
- Installé en silence dans `E:\MF_Install_Beta2` : fichiers présents (programme, VLC, ffmpeg et sa licence), base intègre, index ok, 203 chants du recueil dont 159 avec tonalité. Ouvert : fenêtre prête en 3 s, aucune erreur dans le journal, fermé normalement. Désinstallé : programme et base enlevés.
- La première page de l'installateur montre le nouveau logo, net.
- `docs\TEST_TV_1.0.13.md` complété (partie 8 : logo, projecteur au démarrage, recherche dans un livre, coches, chant de l'église, mise à jour par-dessus avec le chant gardé, export, F1, plantage, copies, Favoris > Projeter).

PRÊT POUR LE TEST FINAL SUR LA TÉLÉ 🏆
