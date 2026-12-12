# Reprendre MessageFlow 1.0.12 (état au 11 décembre 2026, ~16 h 10)

Branche `feature/1.0.12`. Rien n'est publié, rien n'est poussé sur `main`, le site n'a pas changé.

## Commits
- `31696bc` Étape A : thèmes (référence au-dessus du verset, motifs), 46 captures `docs\themes-1.0.12\` régénérées.
- `0f9edca` Étape B : touches de navigation, langues Menus/Contenu séparées, recherche de prédications,
  fond Noir/Blanc/Thème…, erreurs non bloquantes, ~190 textes traduits EN/FR/SW, banc UI `tools\OperatorScenarios`.
- Commit « WIP stabilization » : ce fichier, `docs\GUIDE_RAPIDE_OPERATEUR.md`,
  `docs\STABILITY_REPORT_1.0.12.md` (brouillon, chiffres manquants), `docs\HANDOFF_2026-11-07.md` (ancien).

## Vérifié
- `dotnet test` Release : **214/214** (journal `E:\Cache\mf\logs\B3-full.log`).
- Base de référence `database\messageflow.db` SHA-256 `7F3307C81FF84814EECAE78E19DE08D7F0A57AE8DB6140AACB0AD21D30544676` : inchangée (contrôlée à 16 h 08).

## Règles de travail (Josué)
- Tout sur E: : builds `E:\Cache\mf\artifacts`, journaux `E:\Cache\mf\logs`, temporaires `E:\Cache\mf\tmp`. C: est presque plein.
- Un travail lourd à la fois, hors IDE, RAM disponible mesurée avant (`(Get-Counter '\Memory\Available MBytes').CounterSamples.CookedValue`, deux lectures à 30 s) ; sous 500 Mo : arrêter et prévenir.
- Lanceur : écrire la commande dans `E:\Cache\mf\jobs\<NOM>.cmd`, puis
  `Start-Process pwsh -ArgumentList '-NoProfile','-File','E:\Cache\mf\run.ps1','-Name','<NOM>' -WindowStyle Minimized`
  (journal `E:\Cache\mf\logs\<NOM>.log`, dernière ligne `END ... exit=N`). `run.ps1` met TEMP, NuGet et `MF_LIBRARY_DB` sur E:.
- Relevé de RAM toutes les 30 s : `E:\Cache\mf\ramwatch.ps1` → `E:\Cache\mf\logs\ram.log`.
- Josué a autorisé la prise en main du clavier et de la souris pour les tests UI (il n'utilise pas le PC pendant ce temps).

## Avancement du 11 décembre au soir
- Fait : étape 1 (onglet « Prédications », commit `7c74209`), étape 2 (build + 215/215 tests, `E:\Cache\mf\logs\C1-full.log`).
- Étape 3, fond noir (`F1-fit-black.log`) : 0 débordement, 0 mot coupé, 0 illisible, 0 échec A+/A-/Auto ;
  72 « SONG LINES MERGED » = fausse alerte du vérificateur (il comparait sans l'espace insécable que
  l'affichage met avant ? et !). Vérificateur corrigé (commit suivant), recompilé ; à relancer :
  `F1b-fit-black` puis `F2-fit-white` (fichiers prêts dans `E:\Cache\mf\jobs\`).
- Arrêt à 20 h 17 : RAM disponible sous 500 Mo (411/412/471 Mo) ; VS Code tournait encore (~550 Mo).

## Nuit du 11 au 12 décembre (nouvelle règle RAM : départ > 700 Mo, pause < 500, arrêt < 300 Mo pendant 3 min)
- Porte RAM : `E:\Cache\mf\ramgate.ps1` (journal `E:\Cache\mf\logs\ramgate.log`), lanceur `gated.ps1` / `go.sh`.
- Fond noir `F1b` et fond blanc `F2` : 0 échec dans toutes les catégories.
- Banc UI mis au point (fenêtre principale après le splash, projection déplacée à droite car un seul écran).
- Pause 21 h 3x–21 h 44 : Claude Code a arrêté mes scripts d'attente/enchaînement (mémoire basse) ;
  le banc FR (fenêtre séparée) a continué sans échec. Suite lancée à la main, sans commandes d'arrière-plan.

## Mission de nuit du 12 décembre (pauses mémoire)
- 23 h 24 : build C6 mis en pause par la porte RAM (651 Mo disponibles au départ), reprise automatique à 23 h 27
  (904/976 Mo). Point bas de la nuit : 374 Mo à 23 h 30 (jamais sous 300 Mo). Aucune autre pause.
- 02 h 33 : série U8 arrêtée par moi (pas par manque de mémoire) pour la relancer (U9) sur le code final
  avec la correction des cartes de résultat.

- 02 h 40–03 h 33 : U9 terminé sur le code de 02 h 38 : FR, EN, SW 10/10 chacun, 15 min FR en continu, 0 échec.
  A23 (acceptation FR+EN) 35/35, F3 (fond noir) et F4 (fond blanc) 0 échec sur 43 978 vérifications chacun.
- Défaut trouvé par A23 : « vidéo cassée » était compté OK sans vrai message (projecteur vide). Correctif :
  une vidéo ne part au projecteur qu'une fois ouverte dans l'aperçu, chien de garde 10 s ; banc plus strict.
- 04 h 16 : C13 mis en pause par la porte RAM (431 Mo) ; session interrompue ; reprise à 05 h 06 (777/829 Mo).
- 05 h 09 : C13 vert, 246/246 tests ; commit `d6b6877`. Empreinte de la base inchangée (7F3307C8…30544676).
- 05 h 12 : U10 lancé (acceptation FR/EN/SW, 10 passages par langue, 15 min FR) sur le code final.
- Échecs FR 18/19 (série du 11 déc. 22 h 58, ancien code) : VS Code avait pris le premier plan, les touches
  allaient à VS Code ; corrigé par le contrôle « l'appli a le clavier » (`8f73504`).

- 06 h 06 : tests arrêtés (décision de Josué). Résultats et causes : `docs\NIGHT_REPORT_2026-12-12.md`.
- 06 h 24 : message « vidéo illisible » complété (MP4 H.264, Extensions vidéo HEVC, MKV/WebM), 249/249 tests (`f15803f`).
- 06 h 38 : installeur 1.0.12 (709 158 334 octets, SHA-256 A933A88D…1B999844) ; installation propre `E:\MF_Install_Test8` OK ;
  copié dans `E:\MessageFlow Releases\1.0.12\` avec `SHA256.txt`. Brouillon GitHub v1.0.12 sans fichier ; site sur `release-site-1.0.12`.
- Reste pour Josué : joindre l'installeur au brouillon et publier, puis fusionner `release-site-1.0.12` dans main et pousser.

## Reste à faire, dans l'ordre
1. **Onglet français « Sermons » → « Prédications »** partout dans l'interface française (EN garde « Sermons », SW inchangé sauf erreur) :
   `Nav_Sermons` et tout libellé français qui dit « sermon(s) » (`UiStringsFrench.cs`, `UiStrings1012b.cs`). Vérifier aussi les textes 1.0.11.
   Relancer `NoHardCodedStringsTests` et `Localization1012Tests`.
2. Build complet : `dotnet build MessageFlow.sln -c Release -m:1 -nodeReuse:false -p:UseSharedCompilation=false --artifacts-path E:\Cache\mf\artifacts`, puis `dotnet test` (doit rester tout vert).
3. `VerifyLibraryProjectionFit` en lecture seule, échantillon, fond noir (sans `--theme`) puis fond blanc (`--theme solid-white`), par exemple
   `--only sermons,bible,songs --screens 1280x720,1920x1080 --sample 5`, sortie dans un journal sur E:. Contrôler ensuite l'empreinte de la base.
4. Tests UI (FlaUI) :
   - Copier l'appli : `robocopy E:\Cache\mf\artifacts\bin\MessageFlow.App\release E:\Cache\mf\uiapp /E` (la copie de la base est déjà dans
     `E:\Cache\mf\uiapp\database\messageflow.db`, même empreinte que la référence ; ne jamais lancer l'appli sur la référence).
   - Médias de test : `E:\Cache\mf\media\` (h264.mp4, hevc.mp4, broken.mp4, picture.png), synthétiques.
   - D'abord 1 passage par langue pour mettre au point le banc :
     `E:\Cache\mf\artifacts\bin\OperatorScenarios\release\OperatorScenarios.exe --app E:\Cache\mf\uiapp\MessageFlow.App.exe --langs fr --runs 1 --out E:\Cache\mf\ui`
   - Puis `--langs fr,en,sw --runs 100` (ordre et délais aléatoires, fermeture/réouverture une fois sur cinq), puis `--soak-minutes 60 --langs fr`.
   - Résultats : `E:\Cache\mf\ui\summary-*.json`, `steps.csv`, `run.log`. Objectif : 0 plantage, 0 changement de langue non voulu,
     0 projection perdue, RAM stable ; temps de démarrage, première recherche, ouverture de prédication, plus longue prédication
     (EN `EF-REVELATION-BOOK-7-SEALS` 855 §, FR `FRN62-0318` 911 §, SW `SWA62-0318` 798 §). Tout ce qui dépasse 1 s : corriger ou expliquer.
5. Compléter `docs\STABILITY_REPORT_1.0.12.md` (sections `<!-- RESULTS -->` et `<!-- LANG -->` : chiffres, temps, mémoire, langues).
6. Installeur TEST : version 1.0.12 dans `messageflow.iss` et `src\MessageFlow.App\MessageFlow.App.csproj`, `tools\Installer\build-installer.ps1`
   (son snapshot lit la référence ; recontrôler l'empreinte après), puis copier `dist\MessageFlowMediaSetup.exe` dans
   `E:\MessageFlow Releases\1.0.12-beta\` avec `SHA256.txt`. Contrôler `PRAGMA integrity_check` et l'`integrity-check` FTS5 du snapshot.
   **Pas de GitHub, pas de publication.**
7. Dernière ligne du rapport final : « PRÊT POUR LE TEST EN ÉGLISE » ou la liste exacte des problèmes restants.

## Points connus
- Les fenêtres d'import et d'administration avancée (`ImportPreviewWindow`, `LibraryImportWindow`, `ManageSourcesWindow`, etc., ~80 textes)
  restent en anglais par choix (depuis 1.0.9) ; les fenêtres de l'opérateur sont entièrement traduites et testées.
- Le banc UI n'a encore jamais tourné : s'attendre à quelques réglages (identifiants d'éléments, délais).
- Un serveur Next.js (Yourmart) et Docker/WSL relançaient leurs processus tout seuls ; Josué les ferme.
