# Audit des boutons — MessageFlow 1.0.13 (17 décembre 2026)

Chaque bouton, menu et raccourci est actionné par un outil dans la vraie fenêtre, puis l'effet est contrôlé (texte projeté, image, fichier, message). Les noms des contrôles sont ceux de l'outil, en anglais ; les effets aussi.

**Limites :** l'audit a tourné sur une copie de test de l'application, pas sur la version installée. Une partie de l'anglais a été jouée avec deux écrans ; le reste, le français et le kiswahili avec un seul écran. Certains contrôles anglais datent d'avant les dernières corrections.

**Résultat :** 201 contrôles. OK : EN 200, FR 158, SW 199.

## Cassés, puis corrigés

| Défaut | Vu corrigé dans la vraie fenêtre |
|---|---|
| Après « Tester le projecteur », la première projection était **un écran noir** | oui, SW |
| « Retour » gris dans une prédication après la Bible ou les Chants | test automatique seulement |
| A- sans effet visible sur un long paragraphe en grande taille | Ctrl+- sur la fenêtre du projecteur : oui, FR |
| Boutons du panneau de droite coupés à 150 % | oui |
| « Déjà projeté » absent en kiswahili, prédication ouverte, petit écran | oui, SW |
| « Projeter » dans Favoris et Historique sans effet quand une autre prédication est ouverte | Historique EN et SW, Favoris EN |
| Restauration terminée sans aucun message | oui, EN et SW |
| « Ouvrir le dossier de sauvegarde » restait gris | oui, EN et SW |
| ↓ et ↑ repartaient du mauvais paragraphe dans la liste | oui |
| Puce « Livre » de la Bible qui disparaissait | oui, les trois langues |
| Pas de « Retour aux résultats » après un clic sur un titre de chapitre | oui, EN |
| Puce « Thème… » restée allumée sans choix | oui |
| Page précédente / suivante (télécommandes) ignorées par le projecteur | oui, EN, FR et SW |
| Page libre enregistrée déjà choisie : un clic ne la rouvrait pas | oui |
| Fenêtres d'administration en anglais en FR et SW | en partie |

## Inutiles

- **Retirés :** la carte « Nettoyage avancé » de l'administration (un de ses boutons effaçait les lettres circulaires de Frère Frank) ; F11 sur le projecteur (déjà en plein écran).
- **Masqué :** « Utiliser pour la page libre », quand la fenêtre des thèmes n'est pas ouverte depuis la page libre (toujours gris).

## Notes

1. Réussi à un passage ; au suivant, une autre fenêtre était passée devant MessageFlow.
2. L'outil a noté un échec par erreur : en français, la fenêtre du code et l'administration ont le même titre. Les captures montrent que le code est bien demandé et qu'un mauvais code est refusé (« Code incorrect. »).
3. L'outil avait choisi du noir sur bleu marine, que l'application refuse parce que c'est illisible. OK en EN et SW.

**Favoris > Projeter (paragraphe) :** l'outil n'a pas trouvé le bouton en FR (une fois) ni en SW (deux fois), alors que les captures le montrent. Cause non prouvée, à vérifier sur la télé.

**Administration en français :** presque tout reste non vérifié (erreur 2 de l'outil). Les mêmes boutons sont OK en EN et SW.

## Détail

### Main window

| Bouton ou raccourci | Effet attendu | EN | FR | SW |
|---|---|---|---|---|
| Left bar icon |  | OK | OK | OK |
| Tab |  | OK | OK | OK |

### Main window, Sermons

| Bouton ou raccourci | Effet attendu | EN | FR | SW |
|---|---|---|---|---|
| Filter |  | OK | OK | OK |
| "Show all" link | shows the whole list instead of the first part | OK | OK | OK |
| Year list | lists only that year | OK | OK | OK |
| All languages | finds sermons of the other languages too | OK | OK | OK |
| Search box | finds a sermon by its code | OK | OK | OK |
| Open button on the card | opens the sermon | OK | OK | OK |
| Back to the results | closes the sermon, the results come back | OK | OK | OK |
| Open button in the right panel | opens the selected sermon | OK | OK | OK |
| Chip |  | OK | OK | OK |
| Next match | goes to the next paragraph found | OK | OK | OK |
| Previous match | goes back to the paragraph before | OK | OK | OK |
| Clear (find) | empties the find box | OK | OK | OK |

### Main window, right panel

| Bouton ou raccourci | Effet attendu | EN | FR | SW |
|---|---|---|---|---|
| Project | the paragraph appears on the projector | OK | OK | OK |
| Copy | puts the paragraph in the clipboard | OK | OK | OK |
| Next paragraph | the projector moves on | OK | OK | OK |
| Previous paragraph | the projector goes back | OK | OK | OK |
| A- | smaller text on the projector | OK | OK | OK |
| Auto (best size) | back to the best size | OK | OK | OK |
| A+ | larger text on the projector | OK | OK | OK |
| Next page | next part of a long paragraph on the projector | OK | OK | OK |
| Previous page | the part before | OK | OK | OK |
| Background |  | OK | OK | OK |
| Favourite | adds the paragraph to Favorites | OK | OK | OK |

### Main window, Bible

| Bouton ou raccourci | Effet attendu | EN | FR | SW |
|---|---|---|---|---|
| Bible translation list | changes the translation | masqué exprès | masqué exprès | masqué exprès |
| Search box (words) | finds verses | OK | OK | OK |
| Click on a verse found | opens its chapter | OK | OK | OK |
| Back to results | the list of verses found comes back | OK | OK | OK |
| Chip |  | OK | OK | OK |
| Did you mean… | searches the corrected words | OK | OK | OK |
| Recent searches | runs the earlier search again | OK | OK | OK |
| Find bar ↓ | goes to the next verse found | OK | OK | OK |
| Find bar ↑ | goes back to the verse before | OK | OK | OK |
| Find bar ✕ | closes the bar | OK | OK | OK |
| Project (verse) | the verse appears on the projector | OK | OK | OK |
| Copy (verse) | puts the verse in the clipboard | OK | OK | OK |
| Next verse | the projector moves on | OK | OK | OK |
| Previous verse | the projector goes back | OK | OK | OK |
| Favourite (verse) | adds the verse to Favorites | OK | OK | OK |

### Main window, Songs

| Bouton ou raccourci | Effet attendu | EN | FR | SW |
|---|---|---|---|---|
| Search box (songs) | finds songs | OK | OK | OK |
| Click on a song | shows its parts | OK | OK | OK |
| Project (song) | the part appears on the projector | OK | OK | OK |
| Next part | the projector moves on | OK | OK | OK |
| Previous part | the projector goes back | OK | OK | OK |
| Copy (song) | puts the part in the clipboard | OK | OK | OK |

### Main window, Already projected

| Bouton ou raccourci | Effet attendu | EN | FR | SW |
|---|---|---|---|---|
| Star | keeps the line at the top, saved on disk | OK | OK | OK |
| Star again | lets the line go | OK | OK | OK |
| Click on a line | shows it in the preview, the projector does not change | OK | OK | OK |
| Enter on a line | projects it again | OK | OK | OK |

### Main window, Favorites

| Bouton ou raccourci | Effet attendu | EN | FR | SW |
|---|---|---|---|---|
| Project (paragraph) | the favourite appears on the projector | OK | non vérifié | non vérifié |
| Project (verse) | the verse appears on the projector | OK | OK | OK |
| Copy (verse) | puts the verse in the clipboard | OK | OK | OK |
| Remove (verse) | takes it out of the list | OK | OK | OK |
| Remove (paragraph) | takes it out of the list | OK | OK | OK |

### Main window, History

| Bouton ou raccourci | Effet attendu | EN | FR | SW |
|---|---|---|---|---|
| Project | projects that line again | OK | non vérifié | OK |
| Clear |  | OK | non vérifié | OK |

### Free page

| Bouton ou raccourci | Effet attendu | EN | FR | SW |
|---|---|---|---|---|
| New page | an empty page | OK | OK | OK |
| Kind |  | OK | OK | OK |
| Project | the text appears on the projector | OK | OK | OK |
| Text size list | changes the size of the preview | OK | OK | OK |
| Bold | bold text in the preview | OK | OK | OK |
| Align |  | OK | OK | OK |
| Theme in the gallery | the preview takes the theme | OK | OK | OK |
| Themes… | opens Backgrounds and themes | OK | OK | OK |
| Save | the page is in Saved pages | OK | OK | OK |
| Screen |  | OK | OK | OK |
| Choose a file… | opens the file window and loads the picture | OK | OK | OK |
| Picture |  | OK | OK | OK |
| Paste picture | loads the copied picture | OK | OK | OK |
| Project (picture) | the picture is on the projector | OK | OK | OK |
| Saved page in the list | opens the page again | OK | OK | OK |
| Delete | asks, then removes the saved page | OK | OK | OK |

### Free page, video

| Bouton ou raccourci | Effet attendu | EN | FR | SW |
|---|---|---|---|---|
| Kind |  | OK | OK | OK |
| Play | the video runs | OK | OK | OK |
| Pause | the video stops | OK | OK | OK |
| Position bar | jumps in the video | OK | OK | OK |
| Repeat | ticks and unticks | OK | OK | OK |
| Volume | moves | OK | OK | OK |
| Project (video) | the video runs on the projector | OK | OK | OK |
| Optimise the video | starts the conversion, with its progress | OK | OK | OK |
| Cancel (optimise) | stops the conversion | OK | OK | OK |

### Settings

| Bouton ou raccourci | Effet attendu | EN | FR | SW |
|---|---|---|---|---|
| Settings button (main window) | opens Settings | OK | OK | OK |
| Language | menus change at once, choice saved | OK | OK | OK |
| Projector screen list | changes the screen, choice saved | OK | OK | OK |
| Test the projector | shows a test picture, again closes nothing else | OK | OK | OK |
| Default size list | changes the projector's text, choice saved | OK | OK | OK |
| Choose the logo | opens the file window, logo saved | OK | OK | OK |
| Remove the logo | the logo is forgotten | OK | OK | OK |
| Light theme | light window, choice saved | OK | OK | OK |
| Themes… | opens Backgrounds and themes | OK | OK | OK |
| Close | closes Settings | OK | OK | OK |

### Shortcuts, main window

| Bouton ou raccourci | Effet attendu | EN | FR | SW |
|---|---|---|---|---|
| Ctrl+2 | opens its tab | OK | OK | OK |
| Ctrl+3 | opens its tab | OK | OK | OK |
| Ctrl+4 | opens its tab | OK | OK | OK |
| Ctrl+5 | opens its tab | OK | OK | OK |
| Ctrl+6 | opens its tab | OK | OK | OK |
| Ctrl+1 | opens its tab | OK | OK | OK |
| Ctrl+P | projects | OK | OK | OK |
| Ctrl+C | copies the paragraph | OK | OK | OK |
| → | moves the projector | OK | OK | OK |
| ← | moves the projector | OK | OK | OK |
| Page Down | moves the projector | OK | OK | OK |
| Page Up | moves the projector | OK | OK | OK |
| Space | moves the projector | OK | OK | OK |
| Ctrl+− | smaller text | OK | OK | OK |
| Ctrl+0 | best size | OK | OK | OK |
| Ctrl++ | larger text | OK | OK | OK |
| B | black screen, B again brings the text back | OK | OK | OK |
| L | logo screen, L again brings the text back | OK | OK | OK |
| Esc on a black screen | brings the text back | OK | OK | OK |
| Ctrl+F in a sermon | find box of the sermon | OK | OK | OK |
| ↓ in the find box | next paragraph found | OK | OK | OK |
| ↑ in the find box | paragraph before | OK | OK | OK |
| Shift+Enter in the find box | paragraph before | OK | OK | OK |
| Enter in the find box | projects the paragraph found | OK | OK | OK |
| Esc in the find box | empties it | OK | OK | OK |
| Enter on a paragraph | projects it | OK | OK | OK |
| Esc in an open sermon | back to the results, the projection stays | OK | OK | OK |
| Enter in the search box | searches at once | OK | OK | OK |
| Ctrl+F in Bible (no chapter) | cursor in the Bible search | OK | OK | OK |
| Ctrl+F in Songs | cursor in the song search | OK (1) | OK | OK |
| Ctrl+V on the free page | pastes the copied picture | OK | OK | OK |
| Ctrl+Shift+A | asks for the administration PIN | OK | OK (2) | OK |

### Shortcuts, projector window

| Bouton ou raccourci | Effet attendu | EN | FR | SW |
|---|---|---|---|---|
| → | moves the text | OK | OK | OK |
| ← | moves the text | OK | OK | OK |
| ↓ | moves the text | OK | OK | OK |
| ↑ | moves the text | OK | OK | OK |
| Space | moves the text | OK | OK | OK |
| Backspace | moves the text | OK | OK | OK |
| Ctrl+− | smaller text | OK | OK | OK |
| Ctrl+0 | best size | OK | OK | OK |
| B | black, and back | OK | OK | OK |
| L | logo, and back | OK | OK | OK |
| Esc | closes the projection | OK | OK | OK |
| Esc in the main window | closes the projection when nothing else uses it | OK | OK | OK |
| Page Down | moves the text | OK | OK | OK |
| Page Up | moves the text | OK | OK | OK |

### Main window, Bible

| Bouton ou raccourci | Effet attendu | EN | FR | SW |
|---|---|---|---|---|
| Click on a chapter heading | opens the chapter, with a way back to the results | OK | OK | OK |

### Backgrounds and themes

| Bouton ou raccourci | Effet attendu | EN | FR | SW |
|---|---|---|---|---|
| Theme in the gallery | the preview shows it | OK | OK | OK |
| Background |  | OK | OK | OK |
| Motif list | draws the motif in the preview | OK | OK | OK |
| Motif |  | OK | OK | OK |
| Font list | changes the letters of the preview | OK | OK | OK |
| Text colour list | changes the colour of the letters | OK | non vérifié (3) | OK |
| Margin slider | changes the margins | OK | OK | OK |
| Choose a picture | opens the file window, the picture is in the preview | OK | OK | OK |
| Dark/light slider | darkens the picture | OK | OK | OK |
| Save as new | one theme more in the gallery | OK | OK | OK |
| Save | saves the change, no new theme | OK | OK | OK |
| Use for sermons, Bible and songs | the projector takes the theme | OK | OK | OK |
| Box |  | OK | OK | OK |
| Delete | asks, then removes the theme | OK | OK | OK |
| Close | closes the window | OK | OK | OK |

### Free page

| Bouton ou raccourci | Effet attendu | EN | FR | SW |
|---|---|---|---|---|
| Themes…, Use for the free page | the preview takes the theme chosen in the window | OK | OK | OK |

### Administration, PIN

| Bouton ou raccourci | Effet attendu | EN | FR | SW |
|---|---|---|---|---|
| Administration… (Settings) | asks for the PIN, never opens without it | OK | OK | OK |
| Cancel (PIN) | back to Settings, administration closed | OK | OK | OK |
| OK (first PIN) | keeps the new PIN, opens the administration | OK | OK | OK |
| Close (administration) | closes it | OK | OK | OK |
| OK with a wrong PIN | refused with a message | OK | OK (2) | OK |

### Administration

| Bouton ou raccourci | Effet attendu | EN | FR | SW |
|---|---|---|---|---|
| Screen list | changes the screen, choice saved | OK | non vérifié | OK |
| Test the projector | shows a test picture | OK | non vérifié | OK |
| Projection preview | opens the preview window | OK | non vérifié | OK |
| Refresh the screens | reads the list of screens again | OK | non vérifié | OK |
| Themes | opens Backgrounds and themes | OK | non vérifié | OK |
| Choose the logo | opens the file window, logo saved | OK | non vérifié | OK |
| Remove the logo | the logo is forgotten | OK | non vérifié | OK |
| Library import | opens the import window | OK | non vérifié | OK |

### Administration, Library import

| Bouton ou raccourci | Effet attendu | EN | FR | SW |
|---|---|---|---|---|
| Kind list | sermons or songs | OK | non vérifié | OK |
| Choose files | reads the chosen song file | OK | non vérifié | OK |
| Choose a folder | opens the folder window | OK | non vérifié | OK |
| Import the selection | without a ticked file: a message, nothing imported | OK | non vérifié | OK |
| Close | closes the window | OK | non vérifié | OK |

### Administration

| Bouton ou raccourci | Effet attendu | EN | FR | SW |
|---|---|---|---|---|
| Manage the sources | opens the list of sources | OK | non vérifié | OK |

### Administration, Sources

| Bouton ou raccourci | Effet attendu | EN | FR | SW |
|---|---|---|---|---|
| Source in the list | shows its details | OK | non vérifié | OK |
| Show the test sources | ticks and unticks | OK | non vérifié | OK |
| Import | looks at the source's folder, writes nothing without confirmation | OK | non vérifié | OK |
| Repair the information | asks or reports, no text changed | OK | non vérifié | OK |
| Add a source | opens the form | OK | non vérifié | OK |
| Close | closes the window | OK | non vérifié | OK |

### Administration

| Bouton ou raccourci | Effet attendu | EN | FR | SW |
|---|---|---|---|---|
| Add a sermon source | opens the form | OK | non vérifié | OK |

### Administration, Add a source

| Bouton ou raccourci | Effet attendu | EN | FR | SW |
|---|---|---|---|---|
| Browse | opens the folder window | OK | non vérifié | OK |
| Save the source | an empty form is refused with a message | OK | non vérifié | OK |
| Cancel | closes the form, nothing saved | OK | non vérifié | OK |

### Administration

| Bouton ou raccourci | Effet attendu | EN | FR | SW |
|---|---|---|---|---|
| Import the selected source | looks at the source's folder, writes nothing without confirmation | OK | non vérifié | OK |
| Import a Bible | opens the form | OK | non vérifié | OK |

### Administration, Import a Bible

| Bouton ou raccourci | Effet attendu | EN | FR | SW |
|---|---|---|---|---|
| Browse | opens the file window | OK | non vérifié | OK |
| Preview | counts the verses of the file | OK | non vérifié | OK |
| Start the import | only possible after a clean preview (not pressed: it would add a Bible) | OK | non vérifié | OK |
| Cancel | closes, nothing imported | OK | non vérifié | OK |

### Administration

| Bouton ou raccourci | Effet attendu | EN | FR | SW |
|---|---|---|---|---|
| Repair the information of the source | asks or reports, no text changed | OK | non vérifié | OK |
| Rebuild the search index | asks first; No changes nothing | OK | non vérifié | OK |
| Verify the library | shows the report | OK | non vérifié | OK |
| Back up | writes a complete copy of the library | OK | non vérifié | OK |
| Open the backup folder | opens the folder in Windows | OK | non vérifié | OK |
| Restore | puts the copy back; the library still answers | OK | non vérifié | OK |
| Change the PIN | the new PIN replaces the old one | OK | non vérifié | OK |
| One-time cleanup tools | no longer offered | OK | non vérifié | OK |

### Shortcuts, main window

| Bouton ou raccourci | Effet attendu | EN | FR | SW |
|---|---|---|---|---|
| ↓ in a list | moves the chosen line; the projector waits for Enter | OK | OK | OK |
| ↑ in a list | moves the chosen line; the projector waits for Enter | OK | OK | OK |
| Enter, Enter in the Bible search | shows the best verse, then projects it | OK | OK | OK |
