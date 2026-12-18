# MessageFlow Media 1.0.13

Church operator and projection software for Windows 10 and 11. Free for church use, not for sale. Works offline.

*Version française plus bas.*

## What's new

- **Church songs editor.** Songs tab > *Church songs* > **New song**. Title, language, key, author; Verse / Chorus / Bridge slides (add, duplicate, delete, move, drag); "Chorus after every verse"; **Paste all lyrics** splits at blank lines without changing a word. Size, bold, italic, alignment, text colour and background (colour, gradient, theme or picture), with "Apply to all slides". The preview uses the projector's own drawing. **Project this slide** works before saving. Church songs come up in the normal song search. They live in their own file (`%LOCALAPPDATA%\MessageFlow\user\church_songs.db`), so an update never touches them. **Export all…** and **Import…** move them to another PC as a `.mfsong` file. Deleting a song asks for the administration PIN.
- **The Christian Hymnal.** 203 hymns, word for word from the printed book. Search by number (`25`), title or lyrics; the chorus comes back after every verse. The key is shown to the operator only, never on the projector. Old spellings are found from the modern word: "suffering" finds "suff'ring", "over" finds "o'er".
- **Sermon search.** The main search lists the sermons that contain the phrase (spelling mistakes, a missing word, accents and numbers are tolerated), with only the phrase highlighted. A second search inside the open sermon lists the exact paragraphs; a number goes to that paragraph. Nothing changes on the projector before Enter.
- **Bible search in a book or chapter.** Type a reference (`1 Samuel 2`) and press **Search a phrase in 1 Samuel 2**: a second box searches only that book or chapter.
- **Already projected.** Every row projected today shows a small ✓ and the time. The *Already projected* list under the preview folds to one line and has a handle to change its height; click a row to see it again in the preview, Enter projects it again, the star keeps it on top. Each service starts with an empty list: when MessageFlow is opened on another day, after 4 hours without any projection, or with **New service** in the list header (it asks first; **Undo** stays 10 seconds in the status bar). Starred lines stay; History is never emptied. The list is kept if MessageFlow restarts during the service.
- **Smooth videos.** Video playback now uses VLC. A heavy video (iPhone HEVC, 4K, high bit rate) gets an easy H.264 1080p copy prepared in the background with progress and Cancel; the original file is never changed. The projector changes only when the first picture is ready (no black start), with a short fade. *Optimise the video* stays available for other files.
- **One language setting, and Settings.** Menus and content follow one language, chosen in **Settings** (bottom right): language, projector screen and test, logo, default text size S/M/L/XL, light theme, backgrounds and themes. The arrow keys during a service can no longer change a setting.
- **Administration behind a PIN.** Library import, sources, Bible import, backups and repairs open from Settings or `Ctrl+Shift+A`, after a 4 to 8 digit PIN chosen at first use. Only a salted hash of the PIN is stored.
- **Stability.**
  - At start, MessageFlow checks that the library is whole. If it is missing or damaged, it says so in plain words instead of a technical error.
  - The status line says whether a projector was found.
  - After a crash or a power cut, MessageFlow reopens on the same tab and item and says so. Nothing is projected until you press Enter.
  - **Favourites, favourite verses and history are kept when you install an update** (the old library is put aside by the setup and read at the first start).
  - Every week a small backup of settings, favourites, history and church songs is made (8 kept). *Administration > Restore a copy…* adds back what is missing.
  - **F1** shows all keyboard shortcuts.
- **New logo** everywhere: title bar, taskbar, start screen, installer.

## Fixed

- **Songs fill the screen.** Every song slide (hymnal, songs, church songs, and the editor preview) is shown at the largest size at which the whole slide fits under its title line, with 3 % margins, at most one line per sixth of the screen height. The song's own lines are kept; a line is wrapped at a word only when it would otherwise keep the slide much smaller. Auto fills the screen, A- goes below, A+ never goes past it.
- In a projection window (one screen), the last line of a long sermon paragraph could be cut at the bottom: the title bar and borders were counted as part of the screen.
- Black screen at the first projection after *Test the projection screen*.
- Long sermons were slow to open in Kiswahili (2.8 to 4.7 s, now under 0.4 s).
- *Project* did nothing in Favorites and History when another sermon was open.
- Paragraphs re-split to follow the PDF in FRN62-0318 (Part 1 / Part 2), FRN59-0628E and 14 documents without numbers, without changing the text. A running page title was removed from FRN62-0318 Part 1 §403.
- Hymns 57, 67, 167, 171 and 180 now follow the printed book.
- Buttons cut off at 150 % scaling; *Already projected* missing in Kiswahili on a small screen; lists flashing white at start.
- English left in the French and Kiswahili menus: song parts, the library check report, start-up messages, "Local library", "Circular letter", the default description of a Bible import.
- Dragging a slide could freeze the whole program (Windows drag and drop replaced).
- Removed: *Advanced cleanup* in the administration, and F11 on the projector.

## The library

No sermon, Bible or song text was changed, except the 5 hymns above, corrected to the printed book, and the paragraph splits listed under *Fixed*. The database in the installer passes the SQLite integrity check and both full-text index checks.

## Verified before release

- 483 automated tests pass.
- The real window driven by a tool in English, French and Kiswahili: main flow (sermons, Bible, book search, songs, hymnal, already projected, favourites, history, free page, video), church song editor, settings, F1, backups, crash recovery, administration.
- Installed once on Windows 11: opens in 3 s, no error in the log, uninstalls cleanly.
- **Update over 1.0.12** with the real installers: a church song, a favourite paragraph, a favourite verse and a setting were all still there after the update, and the song was still there after uninstalling.

## Known limitations

- Tested with one screen only: the projector on a real TV, and an original iPhone video, are checked by hand before release.
- In Favorites, *Project* could not be pressed by the test tool (the button is visible); it is checked by hand.
- A heavy video projected before its easy copy is finished can still stutter.
- The keys of hymns 66 and 90 are not shown (not readable in the book).

---

# MessageFlow Media 1.0.13 (français)

Logiciel de projection pour l'église, Windows 10 et 11. Gratuit pour les églises, pas à vendre. Fonctionne sans Internet.

## Nouveautés

- **Éditeur de chants de l'église.** Onglet Chants > *Chants de l'église* > **Nouveau chant**. Titre, langue, tonalité, auteur ; diapositives Couplet / Refrain / Pont (ajouter, dupliquer, supprimer, déplacer, glisser) ; « Refrain après chaque couplet » ; **Coller toutes les paroles** coupe aux lignes vides sans changer un mot. Taille, gras, italique, alignement, couleur du texte et fond (couleur, dégradé, thème ou image), avec « Appliquer à toutes les diapositives ». L'aperçu utilise le dessin du projecteur. **Projeter cette diapositive** marche avant d'enregistrer. Les chants de l'église sortent dans la recherche normale. Ils sont dans leur propre fichier (`%LOCALAPPDATA%\MessageFlow\user\church_songs.db`) : une mise à jour n'y touche jamais. **Exporter tout…** et **Importer…** les passent à un autre PC dans un fichier `.mfsong`. Supprimer un chant demande le code d'administration.
- **The Christian Hymnal.** 203 cantiques, mot pour mot depuis le livre imprimé. Recherche par numéro (`25`), titre ou paroles ; le refrain revient après chaque couplet. La tonalité est montrée à l'opérateur seulement, jamais projetée. Les formes anciennes se trouvent par le mot moderne : « suffering » trouve « suff'ring », « over » trouve « o'er ».
- **Recherche dans les prédications.** La recherche principale donne les prédications qui contiennent la phrase (fautes de frappe, mot manquant, accents et nombres acceptés), seule la phrase est surlignée. Une deuxième recherche dans la prédication ouverte donne les paragraphes exacts ; un numéro va à ce paragraphe. Rien ne change sur l'écran de l'église avant Entrée.
- **Bible : chercher dans un livre ou un chapitre.** Taper une référence (`1 Samuel 2`) puis **Chercher une phrase dans 1 Samuel 2** : une deuxième case cherche seulement dans ce livre ou ce chapitre.
- **Déjà projeté.** Chaque ligne projetée aujourd'hui porte un petit ✓ et l'heure. La liste *Déjà projeté* sous l'aperçu se replie sur une ligne et a une poignée pour changer sa hauteur ; un clic remontre la ligne dans l'aperçu, Entrée la projette à nouveau, l'étoile la garde en haut. Chaque culte commence avec une liste vide : quand MessageFlow est ouvert un autre jour, après 4 heures sans projection, ou avec **Nouveau culte** dans l'en-tête de la liste (il demande d'abord ; **Annuler** reste 10 secondes dans la barre d'état). Les lignes étoilées restent ; l'historique n'est jamais vidé. La liste reste si MessageFlow redémarre pendant le culte.
- **Vidéos fluides.** La lecture utilise maintenant VLC. Pour une vidéo lourde (HEVC d'iPhone, 4K, gros débit), une copie facile H.264 1080p se prépare en arrière-plan, avec progression et Annuler ; le fichier d'origine n'est jamais modifié. L'écran de l'église ne change que quand la première image est prête (pas de départ noir), avec un court fondu. *Optimiser la vidéo* reste proposé pour les autres fichiers.
- **Une seule langue, et Réglages.** Menus et contenu suivent une seule langue, choisie dans **Réglages** (en bas à droite) : langue, écran du projecteur et test, logo, taille du texte S/M/L/XL, thème clair, fonds et thèmes. Les flèches pendant le culte ne peuvent plus changer un réglage.
- **Administration derrière un code.** Import de la bibliothèque, sources, import de Bible, sauvegardes et réparations s'ouvrent depuis Réglages ou `Ctrl+Maj+A`, après un code de 4 à 8 chiffres choisi au premier accès. Seule une empreinte salée du code est gardée.
- **Stabilité.**
  - Au démarrage, MessageFlow vérifie que la bibliothèque est entière. Si elle manque ou est abîmée, il le dit simplement au lieu d'une erreur technique.
  - La barre d'état dit si un projecteur a été trouvé.
  - Après un plantage ou une coupure de courant, MessageFlow rouvre au même onglet et au même élément, et le dit. Rien n'est projeté avant Entrée.
  - **Les favoris, versets favoris et l'historique sont gardés quand on installe une mise à jour** (l'installateur met l'ancienne bibliothèque de côté, lue au premier démarrage).
  - Chaque semaine, une petite copie des réglages, favoris, historique et chants de l'église (8 gardées). *Administration > Remettre une copie…* rajoute ce qui manque.
  - **F1** montre tous les raccourcis clavier.
- **Nouveau logo** partout : barre de titre, barre des tâches, écran de démarrage, installateur.

## Corrigé

- **Les chants remplissent l'écran.** Chaque diapositive de chant (recueil, chants, chants de l'église et aperçu de l'éditeur) est affichée à la plus grande taille où elle tient entière sous la ligne de titre, avec des marges de 3 %, au plus une ligne par sixième de la hauteur. Les lignes du chant sont gardées ; une ligne n'est coupée, à un mot, que si elle garderait sinon toute la diapositive bien plus petite. Auto remplit l'écran, A- descend en dessous, A+ ne va jamais plus loin.
- Dans une fenêtre de projection (un seul écran), la dernière ligne d'un long paragraphe pouvait être coupée en bas : la barre de titre et les bordures étaient comptées comme écran.
- Écran noir à la première projection après *Tester l'écran de projection*.
- Prédications longues lentes à ouvrir en kiswahili (2,8 à 4,7 s, maintenant moins de 0,4 s).
- *Projeter* sans effet dans Favoris et Historique quand une autre prédication était ouverte.
- Paragraphes redécoupés selon le PDF dans FRN62-0318 (Partie 1 / Partie 2), FRN59-0628E et 14 documents sans numéros, sans changer le texte. Un titre courant retiré de FRN62-0318 Partie 1 §403.
- Les cantiques 57, 67, 167, 171 et 180 suivent maintenant le livre imprimé.
- Boutons coupés à 150 % ; *Déjà projeté* absent en kiswahili sur un petit écran ; listes qui clignotaient en blanc au démarrage.
- De l'anglais restait dans les menus français et kiswahili : parties des chants, rapport de vérification de la bibliothèque, messages de démarrage, « Bibliothèque locale », « Lettre circulaire », description par défaut d'un import de Bible.
- Glisser une diapositive pouvait figer tout le programme (glisser-déposer de Windows remplacé).
- Retirés : *Nettoyage avancé* dans l'administration, et F11 sur le projecteur.

## La bibliothèque

Aucun texte de prédication, de Bible ou de chant n'a changé, sauf les 5 cantiques ci-dessus, corrigés selon le livre imprimé, et les découpages de paragraphes listés dans *Corrigé*. La base de l'installateur passe le contrôle d'intégrité SQLite et les deux contrôles d'index plein texte.

## Vérifié avant la sortie

- 483 tests automatiques réussis.
- La vraie fenêtre pilotée par un outil en anglais, français et kiswahili : parcours principal (prédications, Bible, recherche dans un livre, chants, recueil, déjà projeté, favoris, historique, page libre, vidéo), éditeur de chants, réglages, F1, copies, reprise après plantage, administration.
- Installé une fois sur Windows 11 : ouvert en 3 s, aucune erreur dans le journal, désinstallé proprement.
- **Mise à jour par-dessus 1.0.12** avec les vrais installateurs : un chant de l'église, un paragraphe favori, un verset favori et un réglage étaient toujours là après la mise à jour, et le chant était encore là après la désinstallation.

## Limites connues

- Testé avec un seul écran : le projecteur sur une vraie télé et une vidéo d'origine d'iPhone sont vérifiés à la main avant la sortie.
- Dans Favoris, l'outil de test n'a pas pu appuyer sur *Projeter* (le bouton est visible) ; vérifié à la main.
- Une vidéo lourde projetée avant la fin de sa copie facile peut encore saccader.
- Les tonalités des cantiques 66 et 90 ne sont pas affichées (illisibles dans le livre).
