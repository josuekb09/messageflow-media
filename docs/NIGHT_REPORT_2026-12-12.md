# Rapport de nuit — MessageFlow 1.0.12 (11–12 décembre 2026)

Tests arrêtés à 06 h 06 sur décision de Josué ; préparation de la version ensuite. Rien n'est publié :
Josué joint l'installeur au brouillon GitHub et publie lui-même.

## Passages UI automatiques (OperatorScenarios, vraie fenêtre)

| Langue | Code final (`d6b6877`) : 10 passages | Build précédent (`410d6ba`) : 10 passages | Acceptation (code final) | Plantages | Changements de langue non voulus |
|---|---|---|---|---|---|
| EN | 10/10 | 10/10 | 34/35 | 0 | 0 |
| FR | 10/10 | 10/10, + 15 min en continu sans échec | 34/35 | 0 | 0 |
| SW | 9/10 | 10/10 | 33/33 (+1 note : pas de frère Frank en SW) | 0 | 0 |

### Échecs et causes

| Échec | Cause | Classement |
|---|---|---|
| SW passage 2 (r10e-sw) : « background », « open-sermon » (erreurs UI Automation) | VS Code avait pris le clavier et le premier plan | banc de test |
| EN acceptation « black-logo-keys » | Le 1er B est arrivé (« Projector overlay: Black »), puis VS Code a pris le clavier : B, L, L sont partis dans VS Code. Rejoué une fois à 06 h 26 : OK | banc de test |
| FR acceptation « video-vertical-phone » (durée jamais affichée) | Non reproduit : la même suite (texte, image, H.264 720p/1080p, verticale) rejouée une fois à 06 h 26 : OK, durée en 3,3 s. Aucune erreur dans le journal de l'appli. Notée dans les limites connues | non expliqué, non reproduit |
| FR passages 18/19 (série du 11 déc. 22 h 58, ancien code) | Après Ctrl+6 ou Échap, l'appli ne gardait plus le clavier | bug appli corrigé (`fba66df`) |
| Acceptation A23 « video-broken » compté OK sans vrai message | Une vidéo cassée partait au projecteur avant que Windows la sache illisible | bug appli corrigé (`d6b6877`) ; banc rendu strict |

### Temps (code final, médiane / max, ms)

| | EN | FR | SW |
|---|---|---|---|
| Démarrage | 3 583 / 3 855 | 3 640 / 4 545 | 4 499 / 5 416 |
| Première recherche | 1 316 / 2 060 | 1 770 / 3 042 | 1 575 / 3 219 |
| Recherche par code | 1 920 / 2 462 | 2 015 / 3 014 | 1 358 / 1 826 |
| Recherche Bible | 1 172 / 1 642 | 1 218 / 1 623 | 1 181 / 1 523 |
| Ouverture de prédication | 174 / 1 014 | 208 / 490 | 181 / 320 |
| Plus longue prédication | 223 / 1 397 | 203 / 302 | 222 / 291 |
| Mémoire privée max de l'appli | 556 Mo | 533 Mo | 670 Mo |

Ces temps incluent le délai d'UI Automation du banc.

## Autres contrôles

- Tests unitaires : 249/249 (`E:\Cache\mf\logs\C14-full.log`).
- Mise en page (VerifyLibraryProjectionFit), fond noir et fond blanc : 17 640 configurations, 23 722 pages réelles,
  43 978 assertions chacun, 0 échec dans toutes les catégories (F3, F4).
- Base de référence : SHA-256 `7F3307C81FF84814EECAE78E19DE08D7F0A57AE8DB6140AACB0AD21D30544676`, inchangée (contrôlée après l'installeur).
- Base de l'installeur : `integrity_check` ok, comptes vérifiés. Base installée : `integrity_check` ok,
  FTS5 `integrity-check` ok (2 index), 0 favori, 0 historique.
- Installation propre `E:\MF_Install_Test8` (1.0.12+f15803f) : fenêtre en 1,8 s, recherche prête en 3,0 s, 0 erreur dans le journal ;
  recherche, ouverture et projection avec 30 flèches OK en EN, FR et SW (une étape EN « open-short » du banc a lu la liste
  pendant son rafraîchissement : problème de minutage du banc ; l'étape suivante a ouvert et projeté le sermon).

## Mémoire (règle : départ > 700 Mo, pause < 500, arrêt < 300 Mo 3 min)

- Pause C13 à 04 h 16 (431 Mo), reprise à 05 h 06 (777/829 Mo). Point bas de la nuit : 374 Mo (23 h 30). Jamais sous 300 Mo.

## Version

- Installeur : `E:\MessageFlow Releases\1.0.12\MessageFlowMediaSetup.exe`, 709 158 334 octets,
  SHA-256 `A933A88D18BFA9712A9F5205070242244825A593D60D60FE725EE0891B999844` (`SHA256.txt` à côté).
- GitHub : brouillon v1.0.12 sans fichier joint (Josué joint l'installeur et publie).
- Site : branche locale `release-site-1.0.12`, non fusionnée.

PRÊT À PUBLIER
