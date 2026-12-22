# Essai personnel de l'installateur FINAL — MessageFlow Media 1.0.14

Pour Josué, sur ton ordinateur puis avec la télé, environ 45 minutes. Coche chaque point et note à côté ce qui ne va pas. Rien n'est publié tant que tu n'as pas tout validé.

**Installateur :** `E:\MessageFlow Releases\1.0.14\MessageFlowMediaSetup.exe`
- Taille : **707 990 385 octets**
- SHA-256 : `85504FA3CD9D45F7B4D3087E2D607129D5E49B80FC7D9289627E2597FA600ECE`
- Version : 1.0.14

## 0. Avant d'installer
- [ ] Dans PowerShell : `Get-FileHash "E:\MessageFlow Releases\1.0.14\MessageFlowMediaSetup.exe"`. Le résultat est exactement le SHA-256 ci-dessus.
- [ ] Clic droit sur le fichier, puis Propriétés, puis Détails : version 1.0.14, copyright « Josué Kabuya ».
- [ ] Si un MessageFlow 1.0.13 est déjà installé, avant la mise à jour :
  - ajoute un favori de paragraphe, un favori de verset et un chant d'église de test ;
  - choisis le kiswahili comme langue de l'interface ;
  - note ce que tu as fait. Ces éléments doivent tous être là après la mise à jour (partie 2).

## 1. Installation
- [ ] Double-clic sur l'installateur. Windows peut afficher « Windows a protégé votre ordinateur » : clique sur « Informations complémentaires », puis « Exécuter quand même ».
- [ ] La page **Licence** s'affiche, en anglais, avec « Copyright (c) 2026 Josué Kabuya » bien écrit. Le bouton Suivant ne marche qu'après « J'accepte ».
- [ ] La page d'avis pour l'église s'affiche ensuite.
- [ ] Le dossier proposé est sur le disque qui a le plus de place (souvent E:), pas dans Documents ni OneDrive.
- [ ] L'installation se termine sans erreur et MessageFlow s'ouvre.
- [ ] Le dossier installé contient `LICENSE.txt`, `NOTICE.md`, le dossier `licenses` (6 fichiers) et `ffmpeg\LICENSE.txt`.

## 2. Mise à jour qui garde tout (seulement si la 1.0.13 était installée)
- [ ] Le favori de paragraphe, le favori de verset et le chant d'église de test sont toujours là.
- [ ] L'historique des projections est toujours là.
- [ ] La langue choisie avant la mise à jour est gardée.
- [ ] Le favori de paragraphe ouvre bien le même texte qu'avant.

## 3. Sur l'ordinateur, sans la télé
- [ ] **Réglages**, puis « À propos » : « Version 1.0.14. Copyright © 2026 Josué Kabuya… ».
- [ ] Le bouton « Licence et mentions » ouvre la licence, NOTICE et la liste des composants tiers. La phrase sur l'anglais est dans la langue choisie (EN, FR, SW).
- [ ] Réglages : les deux liens de Krefeld ouvrent le site et les retransmissions dans le navigateur (internet nécessaire). La mention « non affilié » est visible.
- [ ] Bibliothèque, Frère Frank, anglais : les nouveaux documents sont là (par exemple le livre `Traditional Christianity`).
- [ ] Recherche d'un sermon par titre, par code (`57-0908E`) et par une phrase : les résultats arrivent tout de suite, sans internet.
- [ ] **Un des 20 numéros retirés.** Ouvre `57-0908E`, et tape `308` dans la recherche de la prédication :
  - le résultat est « Paragraph 307-308 » ;
  - le texte du paragraphe ne contient plus « 308 » au milieu ;
  - compare-le avec le cas 1 de `planche-1.png` (dossier privé `audit-1.0.14\numeros-dans-texte`) : seul le numéro a disparu.
- [ ] Même chose en français : ouvre `FRN57-1002`, tape `500`. Le résultat est « Paragraphe 499-500 », et le numéro « 500 » n'apparaît plus au milieu du texte (cas 18 de `planche-4.png`).
- [ ] Kiswahili : ouvre `SWA62-0318`, tape `17`. Deux boutons s'affichent (« 1/2 » et « 2/2 », avec leur page). Choisis le second, puis appuie sur Entrée : c'est lui qui est projeté. Échap laisse la prédication ouverte.
- [ ] Bible : `John 3:16`, `Jean 3:16`, `Yohana 3:16`.
- [ ] Chants : `25`, puis un chant d'église.
- [ ] Page libre :
  - du texte ;
  - une image ;
  - une vidéo courte : lecture, pause, avance, volume ;
  - une image puis le type « Vidéo » : MessageFlow ne doit pas essayer de lire l'image.
- [ ] Pour une très grosse vidéo (plus de 20 Mo) : MessageFlow prépare une « copie légère ». Quand elle est prête, l'**aperçu** peut repartir du début. C'est la limite connue. La vidéo déjà projetée ne doit pas s'arrêter.

## 3 bis. Les trois corrections du 22 décembre (à essayer en premier)
- [ ] **Plus de ligne coupée.** Projette `Titus 1:7` : le dernier mot, « lucre; », se voit en entier. Même chose avec `Tite 1:7` et `Tito 1:7`.
- [ ] **Un verset reste sur un écran.** `Esther 8:9` et, en kiswahili, `2 Mambo ya Nyakati 33:19` (le plus long) : tout le verset est là, sans « page 1/2 », même après A+.
- [ ] **Une partie de chant reste sur un écran**, même longue, même après A+.
- [ ] **Un long paragraphe de prédication** garde ses pages ; la flèche droite montre la suite.
- [ ] **Recherche dans la prédication.** Ouvre `47-1221`, Ctrl+F :
  - `king` : 0 résultat (ce mot n'y est pas) ;
  - `go` : §7, §9, §13 et §16, avec le mot en bleu vif sur la carte ;
  - « Occurrence suivante » et « Occurrence précédente » passent de l'un à l'autre et font le tour.
- [ ] Une expression dans toute la bibliothèque (`the evening light`) : elle est en bleu vif sur les cartes et visible tout de suite dans l'aperçu à droite.
- [ ] Même chose avec le thème clair (Réglages) : le bleu se lit bien. Je ne l'ai pas vu à l'écran.
- [ ] Éditeur de chants : une diapositive très chargée affiche une petite note. Relis la phrase en kiswahili : « Maneno ni mengi kwa skrini moja: maandishi yatakuwa madogo. Gawanya slaidi ili yaonekane makubwa zaidi. »

## 4. Avec la télé (une personne au clavier, une au fond de la salle)
- [ ] Brancher la télé, puis Windows + P, puis « Étendre ». Dans Réglages, l'écran du projecteur est la télé. « Tester l'écran de projection » : la mire apparaît sur la télé.
- [ ] **Frère Frank en anglais** : `Traditional Christianity`, un paragraphe court puis un long.
  - Le titre est en haut au centre, grand, et se lit du fond.
  - Le texte est centré.
  - Le paragraphe long passe en pages ; la flèche droite affiche la page suivante.
  - Aucun mot n'est coupé.
- [ ] **Bible en kiswahili** : `Yohana 3:16`, puis un long verset (`Esta 8:9`). Titre en haut, texte centré, tout le verset sur un seul écran.
- [ ] Un paragraphe court de Frère Branham remplit l'écran en grand. Un paragraphe long passe en pages, jamais en petits caractères.
- [ ] Un chant et un chant d'église : même mise en page (titre en haut, texte centré).
- [ ] Une page libre avec du texte : le titre est en haut.
- [ ] La taille du texte ne change pas de façon visible quand une diapositive apparaît.
- [ ] A- et A+ changent seulement la diapositive suivante ; Auto revient à la taille automatique.
- [ ] Écran noir (B), puis logo (L), puis Échap : retour au texte.
- [ ] Une vidéo projetée sur la télé : lecture fluide, pause, reprise.

## 5. Fin
- [ ] Fermer MessageFlow puis le rouvrir : chants d'église, favoris, historique et réglages sont toujours là.
- [ ] (Facultatif) Désinstaller : les chants d'église restent sur l'ordinateur.

## Décision
- [ ] Tout est coché : je donne mon accord pour publier la 1.0.14.
  - Claude enverra la branche propre `release/1.0.14-clean` et préparera le brouillon de version avec cet installateur.
  - Tu publies toi-même la version sur GitHub.
  - Ensuite seulement, le site est mis à jour avec la version, la taille et le SHA-256 ci-dessus, puis déployé.
- [ ] Quelque chose ne va pas : note le point et le numéro de la ligne ; rien n'est publié.
