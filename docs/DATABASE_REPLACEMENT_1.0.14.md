# Remplacement de la base principale (1.0.14) — à faire seulement après l'accord de Josué

## Les fichiers
| Fichier | SHA-256 (début) | Rôle |
|---|---|---|
| `database\messageflow.db` | `75AFE0B2…` | Base principale actuelle (1.0.13) |
| `database\backups\messageflow_before_1.0.14_20261221.db` | `75AFE0B2…` | Sauvegarde identique de la base principale |
| `E:\Cache\mf\dbtest\import.db` | `EF49EC5F…` | Base principale + 45 documents de Frère Frank |
| `E:\Cache\mf\dbtest\experimental.db` | `95CEE575…` | `import.db` + corrections approuvées + numéros imprimés |

Si Josué approuve aussi le retrait des 20 numéros restés dans le texte, il se fait d'abord sur `experimental.db`.
Les contrôles sont alors refaits, et le SHA-256 de cette base change.

## Fait le 22 décembre 2026, après l'accord de Josué
- Les 20 numéros approuvés ont été retirés de `experimental.db`, sauvegardée avant sous `E:\Cache\mf\dbtest\experimental_before_20numbers_20261222.db` (`95CEE575…`).
- Validation de la copie corrigée (`CA9E23DE…`) :
  - intégrité ok, clés étrangères 0, `integrity-check` ok pour les deux index ;
  - 3 138 sermons (EN 1 399, FR 1 117, SW 622), 547 988 paragraphes, chacun dans l'index ;
  - versets bibliques 93 373, chants 1 340, sections de chants 8 869, numéros imprimés 13 648 ;
  - aucun paragraphe vide, aucun sermon sans paragraphe ;
  - aucun identifiant de sermon ou de paragraphe de l'ancienne base perdu.
- Remplacement par une copie simple du fichier.
  - La base principale a maintenant l'empreinte `CA9E23DE2279C5263882EC1B9E7247F3544B50DF3DD7B587CC39C73545998771`.
  - La sauvegarde 1.0.13 `75AFE0B2…` est gardée.
- Pour revenir en arrière : la commande ci-dessous, inchangée.

## Remplacer (MessageFlow fermé)
```powershell
$main = "E:\My Projects\MessageFlow\database\messageflow.db"
$exp  = "E:\Cache\mf\dbtest\experimental.db"
# 1. La sauvegarde existe et a la même empreinte que la base principale
(Get-FileHash $main).Hash; (Get-FileHash "E:\My Projects\MessageFlow\database\backups\messageflow_before_1.0.14_20261221.db").Hash
# 2. Aucun fichier -wal ou -shm à côté de la base principale
Get-ChildItem "$main-*"
# 3. Copie simple du fichier (pas de VACUUM INTO, qui a déjà abîmé un index de recherche)
Copy-Item $exp $main
# 4. L'empreinte doit être celle de la copie expérimentale
(Get-FileHash $main).Hash
```
Ensuite :
- `PRAGMA integrity_check` ;
- `integrity-check` des deux index de recherche ;
- la suite complète des tests ;
- l'application réelle ouverte une fois.

## Revenir en arrière
```powershell
Copy-Item "E:\My Projects\MessageFlow\database\backups\messageflow_before_1.0.14_20261221.db" "E:\My Projects\MessageFlow\database\messageflow.db"
(Get-FileHash "E:\My Projects\MessageFlow\database\messageflow.db").Hash   # doit commencer par 75AFE0B2
```

## Chez les églises
- L'installateur met l'ancienne bibliothèque de côté (`messageflow-previous.db`).
- Au démarrage suivant, MessageFlow y reprend les favoris et l'historique, par identifiant.
- Les identifiants des paragraphes n'ont pas changé : les favoris restent sur le même texte.
- Seule exception connue : 60 favoris de deux sermons importés deux fois peuvent retomber sur leur jumeau, qui a le même texte.
- Les chants d'église sont dans un fichier à part, que l'installateur ne touche pas.
