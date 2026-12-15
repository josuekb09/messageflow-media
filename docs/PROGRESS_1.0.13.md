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
