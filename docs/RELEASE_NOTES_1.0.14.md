# MessageFlow Media 1.0.14

Church operator and projection software for Windows 10 and 11. Free for church use, not for sale. Works offline.

*Version française plus bas.*

This version fixes what went wrong during the service of Sunday 20 December.

## What's new

- **Larger text and titles**, solid white on black, always as large as the screen allows.
- **Every Bible verse and every song section whole on one screen.** Only long sermon paragraphs, and long free pages, have several pages.
- **An exact search inside a sermon**, with the words found in bright blue.
- **45 more Brother Frank documents in English.**

## Fixed

- **Large text for everything.** Bible verses, Brother Branham, Brother Frank, songs, hymns, church songs and free pages now follow one rule: the largest size at which the whole text fits the projector, with 3 % margins. Before, only songs did.
- **A Bible verse or a song section is always whole, on one screen.** Only a long sermon paragraph (or a long free page) is cut into pages, at the end of a sentence, and then a line is never lower than 1/14 of the screen height. A very long verse or section becomes smaller instead.
- **No cut line.** The last line of some texts could be cut at the bottom of the screen; the text is now drawn exactly as it is measured.
- **No size change in front of the congregation.** The size is final before the slide appears. **A-** and **A+** now act on the next slide only; **Auto** goes back to the rule. A+ never cuts a text that fits on one screen.
- **Bolder text**: solid white on dark, solid black on light.
- **Titles twice as large.** "John 3:16" can be read from the back. A long title takes two even lines and is never cut.
- **One layout everywhere**: title at the top centre, text centred below it, for the Bible, sermons, books, songs and free pages.
- **Settings is always visible.** It is in the top bar, next to A- / Auto / A+, whether the window is maximized or not, also on small screens at 125 % and 150 %.
- The projection window is placed correctly when the computer and the projector use different Windows scaling.
- A free page that held a picture and is switched to Video no longer tries to play the picture.
- **Finding words in a sermon is exact.** "king" no longer finds "kind" or "sing". The exact phrase hides the paragraphs where its words are only scattered, and quotation marks ask for the exact phrase only. A long word with a typing mistake is still found.
- **The words found are easy to see**: bright blue on the list and in the preview, every place of them. The card shows the part of the paragraph that holds them. Previous Match and Next Match start from the paragraph you are on.
- **The text stays readable in the right panel** on a small screen, also during a search in a sermon with the page buttons shown. No button was removed.
- Words quoted German-style (»word«) no longer stick together on one line and shrink the text.

## New in the library

- **45 Brother Frank documents in English**: 12 books and brochures ("Traditional Christianity" and "God and His Plan with Humanity" among them), 2 circular letters (October 2007, end of 2018) and 31 meetings.
- Every source file was compared with the library: `docs/LIBRARY_INVENTORY_1.0.14.md`.
- No existing Bible or song text was changed.

## Closer to the printed books

- **Paragraph numbers as printed.** In 53 sermons, our numbering differed from the printed PDF. MessageFlow now shows, searches and projects the number printed in the book. When one of our paragraphs holds two printed ones, it shows both ("264-265"). When the PDF prints the same number twice, MessageFlow offers both places, with the page and the first words.
- **Import errors corrected, checked against the PDF pages**: page headers caught inside a paragraph, words stuck together, hyphens lost at line ends, the end of a title repeated in the first paragraph. 11,021 paragraphs out of 547,988. No word was rewritten; every uncertain case was left as it was.
- **Paragraph numbers caught inside the text removed**: in 19 paragraphs, 20 printed margin numbers had been read as words. They were checked one by one on the PDF page and removed; the printed numbers are still shown for these paragraphs.
- Favourites and history stay on the same paragraphs.

## Changed

- Settings has two links to the original publisher of Brother Frank's documents (Freie Volksmission, Krefeld, and its broadcasts): https://www.freie-volksmission.de/ and https://hub.freie-volksmission.de/transmissions/. They open in the web browser. MessageFlow Media is not affiliated with or endorsed by Freie Volksmission.
- On a small screen, Settings scrolls and its bottom buttons stay visible.
- The default text size (S/M/L/XL) is gone from Settings: the text always takes the largest size that fits.

## Known limitations

- "Traditional Christianity" comes from a scan. Two readings were compared and the differences checked on the page images; a small reading error may remain.
- The circular letter of April 2009 stays hidden (damaged font in the PDF), and no complete PDF of the April 1998 letter was found.
- No Brother Frank text in Kiswahili was found in the source folders.
- Free page themes keep their own margins, wider than 3 %.
- A PDF that you import yourself keeps its words, but curly quotes and long dashes become plain ones, and a hyphen at the end of a line can be lost. The library delivered with the app is not concerned.
- Three sermons are stored twice (63-0126, FRN60-0522M, FRN65-1125); a favourite may open the identical copy.

---

# MessageFlow Media 1.0.14 (français)

Logiciel de projection pour l'église, Windows 10 et 11. Gratuit pour les églises, pas à vendre. Fonctionne sans Internet.

Cette version corrige ce qui n'a pas marché pendant le culte du dimanche 20 décembre.

## Nouveautés

- **Texte et titres plus grands**, blanc pur sur noir, toujours aussi grands que l'écran le permet.
- **Chaque verset et chaque partie de chant en entier sur un seul écran.** Seuls les longs paragraphes de prédication et les longues pages libres ont plusieurs pages.
- **Une recherche exacte dans une prédication**, avec les mots trouvés en bleu vif.
- **45 documents de plus de Frère Frank en anglais.**

## Corrigé

- **Grand texte partout.** Versets, Frère Branham, Frère Frank, chants, cantiques, chants d'église et pages libres suivent une seule règle : la plus grande taille qui tient sur l'écran, avec 3 % de marge. Avant, seuls les chants le faisaient.
- **Un verset ou une partie de chant reste toujours entier, sur un seul écran.** Seul un long paragraphe de prédication (ou une longue page libre) est coupé en pages, à la fin d'une phrase ; ses lignes ne font alors jamais moins de 1/14 de la hauteur de l'écran. Un verset très long devient plus petit.
- **Plus de ligne coupée.** La dernière ligne de certains textes pouvait être coupée en bas de l'écran ; le texte est maintenant affiché exactement comme il est mesuré.
- **La taille ne change plus devant l'assemblée.** Elle est fixée avant l'affichage. **A-** et **A+** agissent seulement sur la diapositive suivante ; **Auto** revient à la règle. A+ ne coupe jamais un texte qui tient sur un écran.
- **Texte plus gras** : blanc pur sur fond sombre, noir pur sur fond clair.
- **Titres deux fois plus grands.** « Jean 3:16 » se lit du fond de l'église. Un titre long prend deux lignes égales et n'est jamais coupé.
- **Une seule mise en page** : titre en haut au centre, texte centré dessous, pour la Bible, les sermons, les livres, les chants et les pages libres.
- **Le bouton Réglages est toujours visible**, dans la barre du haut, à côté de A- / Auto / A+, fenêtre agrandie ou non, même sur un petit écran à 125 % ou 150 %.
- La fenêtre de projection se place bien quand l'ordinateur et le projecteur n'ont pas la même échelle Windows.
- Une page libre qui contenait une image et passe au type Vidéo n'essaie plus de lire l'image.
- **La recherche dans une prédication est exacte.** « king » ne trouve plus « kind » ni « sing ». L'expression exacte passe avant les paragraphes où ses mots sont dispersés, et les guillemets demandent l'expression exacte seulement. Un mot long avec une faute de frappe est toujours trouvé.
- **Les mots trouvés se voient bien** : en bleu vif dans la liste et dans l'aperçu, partout où ils se trouvent. La carte montre le passage du paragraphe qui les contient. Occurrence précédente et Occurrence suivante partent du paragraphe où vous êtes.
- **Le texte reste lisible dans le panneau de droite** sur un petit écran, même pendant une recherche dans une prédication avec les boutons de page. Aucun bouton n'a été retiré.
- Les mots entre guillemets à l'allemande (»mot«) ne restent plus collés sur une ligne en rétrécissant le texte.

## Nouveau dans la bibliothèque

- **45 documents de Frère Frank en anglais** : 12 livres et brochures (dont « Traditional Christianity » et « God and His Plan with Humanity »), 2 lettres circulaires (octobre 2007, fin 2018) et 31 réunions.
- Chaque fichier source a été comparé à la bibliothèque : `docs/LIBRARY_INVENTORY_1.0.14.md`.
- Aucun texte de Bible ou de chant déjà présent n'a été modifié.

## Plus proche des livres imprimés

- **Numéros de paragraphe comme dans le livre.** Dans 53 sermons, notre numérotation différait du PDF. MessageFlow affiche, cherche et projette maintenant le numéro imprimé. Quand un de nos paragraphes en contient deux, il montre les deux (« 264-265 »). Quand le PDF imprime deux fois le même numéro, MessageFlow propose les deux endroits, avec la page et les premiers mots.
- **Erreurs d'import corrigées, vérifiées sur les pages du PDF** : en-têtes de page pris dans un paragraphe, mots collés, traits d'union perdus en fin de ligne, fin de titre répétée dans le premier paragraphe. 11 021 paragraphes sur 547 988. Aucun mot n'a été réécrit ; tout cas douteux est resté tel quel.
- **Numéros de paragraphe pris dans le texte retirés** : dans 19 paragraphes, 20 numéros imprimés dans la marge avaient été lus comme des mots. Ils ont été vérifiés un par un sur la page du PDF puis retirés ; les numéros imprimés restent affichés pour ces paragraphes.
- Les favoris et l'historique restent sur les mêmes paragraphes.

## Changé

- Les réglages ont deux liens vers l'éditeur d'origine des documents de Frère Frank (Freie Volksmission, Krefeld, et ses retransmissions) : https://www.freie-volksmission.de/ et https://hub.freie-volksmission.de/transmissions/. Ils s'ouvrent dans le navigateur. MessageFlow Media n'est ni affilié à la Freie Volksmission ni approuvé par elle.
- Sur un petit écran, la fenêtre des réglages défile et ses boutons du bas restent visibles.
- La taille de texte par défaut (S/M/L/XL) n'est plus dans les réglages : le texte prend toujours la plus grande taille possible.

## Limites connues

- « Traditional Christianity » vient d'un scan. Deux lectures ont été comparées et les différences vérifiées sur l'image des pages ; une petite faute de lecture peut rester.
- La lettre d'avril 2009 reste cachée (police abîmée dans le PDF). Aucun PDF complet de la lettre d'avril 1998 n'a été trouvé.
- Aucun texte de Frère Frank en swahili n'a été trouvé dans les dossiers.
- Les thèmes de page libre gardent leurs propres marges, plus larges que 3 %.
- Un PDF que vous importez vous-même garde ses mots, mais les guillemets courbes et les tirets longs deviennent simples, et un trait d'union en fin de ligne peut disparaître. La bibliothèque fournie n'est pas concernée.
- Trois sermons sont présents deux fois (63-0126, FRN60-0522M, FRN65-1125) ; un favori peut ouvrir la copie identique.

## Installer / Installateur

`MessageFlowMediaSetup.exe` — 707,990,385 bytes

SHA-256: `85504FA3CD9D45F7B4D3087E2D607129D5E49B80FC7D9289627E2597FA600ECE`
