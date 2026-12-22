# Guide de l'opérateur — MessageFlow 1.0.12

Pour la personne qui projette pendant le culte. Les mots entre « » sont ceux qui s'affichent à l'écran.
Une page à imprimer suffit : les deux encadrés « Avant le culte » et « Pendant la projection » sont l'essentiel.

---

## 1. Avant le culte (5 minutes)

1. Branchez le projecteur (ou le deuxième écran) **avant** d'ouvrir MessageFlow.
2. Ouvrez MessageFlow. Après quelques secondes, la zone de recherche est prête.
3. En haut à droite, vérifiez les deux langues :
   - **Menus** = la langue des boutons (par exemple « Français ») ;
   - **Contenu** = la langue des prédications, de la Bible et des chants.
   Elles sont indépendantes et MessageFlow les garde pour la prochaine fois. Elles ne changent que si
   vous ouvrez la liste vous-même et choisissez une autre langue.
4. Panneau de droite, **Fond** : « Noir », « Blanc » ou « Thème… ». Un clic suffit, le choix est gardé.
   Le texte garde la même taille, seule la couleur change.
5. **Ctrl+P** (ou « Projeter ») ouvre la projection sur le projecteur. Faites un essai avec un verset.

## 2. Les onglets

| Raccourci | Onglet |
|---|---|
| **Ctrl+1** | « Prédications » (Frère Branham et Frère Frank) |
| **Ctrl+2** | « Bible » |
| **Ctrl+3** | « Chants » |
| **Ctrl+4** | Favoris |
| **Ctrl+5** | Historique |
| **Ctrl+6** | « Page libre » (annonces, image, vidéo) |

## 3. Trouver une prédication

Onglet « Prédications » (**Ctrl+1**). Tapez ce dont vous vous souvenez, puis **Entrée** :

- un bout du titre, même avec une faute ou sans accent : `le septieme sceau` (sans accent), `muhuri wa saba` (en kiswahili) ;
- une date, écrite comme vous voulez : `28/11/1965`, `28 novembre 1965`, `1965-11-28` ;
- un code : `65-1128M`, `FRN62-0318` ;
- un lieu et une année (Frère Frank) : `krefeld 2019`.

Les prédications trouvées par leur titre, leur date ou leur code viennent en premier, puis les
paragraphes qui contiennent vos mots.

- Pastilles : « Toutes les sources » · « Frère Branham » · « Frère Frank » · « Cette prédication ».
- Une recherche en français ne montre que du contenu en français. Cochez « Toutes les langues »
  pour chercher aussi dans les autres langues.
- Cliquez une prédication : tous ses paragraphes s'ouvrent dans l'ordre.
- **Dans la prédication ouverte** : **Ctrl+F** (ou la pastille « Cette prédication »), tapez les mots ;
  **Entrée** = suivant, **Maj+Entrée** = précédent. Les paragraphes trouvés sont surlignés.

## 4. Bible et chants

- **Bible (Ctrl+2)** : tapez une référence (`Jean 3:16`) ou une phrase dont vous vous
  souvenez (`la lumière luit dans les ténèbres`). **Ctrl+F** cherche dans le chapitre ouvert.
- **Chants (Ctrl+3)** : tapez le titre ou quelques mots du chant.

## 5. Pendant la projection

| Pour… | Touche |
|---|---|
| Avancer | **flèche droite**, **flèche bas**, **Page suivante**, **Espace**, ou la télécommande de présentation |
| Reculer | **flèche gauche**, **flèche haut**, **Page précédente** |
| Écran noir | **B** |
| Logo de l'église | **L** |
| Revenir au texte | **Échap** (ou appuyer encore sur B ou L) |
| Diapositive suivante : texte plus petit / automatique / plus grand | « A- », « Auto », « A+ » (ou **Ctrl+moins**, **Ctrl+0**, **Ctrl+plus**) |

- Ces touches font avancer le texte même juste après avoir utilisé une liste en haut de la fenêtre :
  elles ne changent **jamais** la langue ni la taille du texte.
- Un paragraphe trop long pour un écran est coupé en plusieurs écrans, entre deux phrases ;
  « suivant » montre la suite. Aucun mot n'est coupé et le texte n'est jamais modifié.

## 6. Page libre (annonces, image, vidéo)

- Onglet « Page libre » (**Ctrl+6**) : choisissez « Texte », « Image » ou « Vidéo », puis « Projeter ».
- Le texte est projeté exactement comme vous l'avez tapé.
- Vous pouvez glisser un fichier dans la page, ou le copier dans l'Explorateur puis faire **Ctrl+V**.
  Cliquez d'abord en dehors de la zone de texte : quand vous êtes en train d'écrire, **Ctrl+V** colle du texte.
- Vidéo : utilisez un fichier **MP4 (H.264)**. Si Windows ne peut pas lire une vidéo, un message le dit ;
  si cela arrive pendant la projection, le projecteur revient tout seul au contenu précédent
  (jamais d'écran vide).
- **Vidéo que Windows ne sait pas lire.** Une vidéo n'est envoyée au projecteur qu'une fois ouverte
  dans l'aperçu : si elle ne s'ouvre pas, un message le dit et le projecteur garde ce qu'il montrait.
  - Format qui fonctionne toujours (recommandé) : **MP4 (H.264)**. Les MOV et WMV courants fonctionnent aussi.
  - Vidéos **HEVC** (souvent celles d'un iPhone ou d'un téléphone récent) : Windows a besoin de
    « **Extensions vidéo HEVC** », à installer depuis le **Microsoft Store**.
  - **MKV** et **WebM** : peuvent ne pas être lus.
  - Que faire : convertissez la vidéo en MP4 (H.264) avant le culte (par exemple avec l'application
    Clipchamp de Windows, ou HandBrake), ou installez Extensions vidéo HEVC, puis collez-la de nouveau.
    Essayez toujours la vidéo dans « Page libre » avant le culte.

## 7. Si quelque chose ne va pas

- MessageFlow ne se ferme pas et ne vide pas le projecteur à cause d'une erreur : un message s'affiche
  en bas de la fenêtre, dans votre langue, et vous pouvez continuer.
- La projection a disparu : **Ctrl+P** la rouvre avec le paragraphe, le verset ou le chant sélectionné.
- La langue n'est pas la bonne : ouvrez « Menus » ou « Contenu » en haut à droite et choisissez-la.
- Le détail de chaque erreur est écrit dans le dossier `logs` de MessageFlow (fichier `app-startup.log`).
  Envoyez ce fichier à la personne qui s'occupe de MessageFlow, avec l'heure du problème.

---

### Aide-mémoire (à garder près du clavier)

**Ctrl+1** Prédications · **Ctrl+2** Bible · **Ctrl+3** Chants · **Ctrl+6** Page libre · **Ctrl+P** Projeter
**→ ↓ Espace** suivant · **← ↑** précédent · **B** noir · **L** logo · **Échap** retour · **Ctrl+F** chercher dedans
