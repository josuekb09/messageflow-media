# Writes docs/HYMNAL_REVIEW.md (French, for Josue) from pdf-songs.json and keys.json.
import json, sys
songs = json.load(open(r'E:\Cache\mf\hymnal\pdf-songs.json', encoding='utf-8'))
k = json.load(open(r'E:\Cache\mf\hymnal\keys.json', encoding='utf-8'))
keys = {int(n): v for n, v in k['keys'].items()}
unsure = {int(n): v for n, v in k['unsure'].items()}
none = set(k['none_printed']); unseen = set(k['unseen'])
diffs = {int(n): v for n, v in k['differences'].items()}
by = {s['number']: s for s in songs}
# 17 December 2026: the printed book is the real source (book_corrections.json).
book = json.load(open(r'E:\My Projects\MessageFlow\tools\ImportChristianHymnal\book_corrections.json', encoding='utf-8'))
for c in book['songs']:
    by[c['number']]['stanzas'] = c['stanzas']
L = []
w = L.append
w('# The Christian Hymnal — relecture (1.0.13, phase 8)\n')
w('Texte de référence : `E:\\The christian hymnal\\The Christian Hymnal v4.pdf` (203 chants ; 64 n\'existe pas ; 113 à 130 manquent volontairement).')
w('Comparé aux 24 photos du livre imprimé du même dossier. **Le livre imprimé est la vraie source** (décision de Josué, 17 décembre 2026) : 5 chants du PDF ont été corrigés d\'après le livre, tout le reste est le texte du PDF, tel quel.\n')
nch = sum(1 for s in songs if any(st['kind'] == 'chorus' for st in s['stanzas']))
w('## Résumé\n')
w(f'- 203 chants importés : numéro, titre, couplets ; **{nch}** ont un CHORUS, répété après chaque couplet ; les **{203-nch}** autres restent couplet après couplet.')
w(f'- Recherche par numéro (taper `25`), par titre et par paroles. Recueil affiché « The Christian Hymnal » dans les résultats (langue : anglais).')
w(f'- Tonalité : **{len(keys)}** lues avec certitude sur les photos, montrées à l\'opérateur seulement (carte du résultat et ligne d\'aperçu, « Tonalité : Ab »), **jamais projetées**.')
w(f'- {len(by) - len(unseen)} chants vus sur les photos, {len(unseen)} non photographiés (sans tonalité pour l\'instant).')
w(f'- Différences de texte livre / PDF : {sum(1 for n in diffs if n not in (111, 148))} chants, toutes tranchées (liste ci-dessous) ; tout le reste vu sur les photos est identique mot pour mot.\n')
w('## Tonalités à vérifier\n')
w('| N° | Titre | Ce qui a été lu | Importé |')
w('|---|---|---|---|')
for n, note in sorted(unsure.items()):
    w(f'| {n} | {by[n]["title"]} | incertain : {note} | non |')
for n in sorted(none):
    w(f'| {n} | {by[n]["title"]} | aucune tonalité imprimée sur la ligne du titre (caractères d\'une autre police, page collée ?) | non |')
w(f'| 173 | {by[173]["title"]} | **Bb** sur le gros plan net (1.13.54 PM), « Eb » lu sur la photo floue (10.47.59 AM) : vérifié à l\'œil, Bb | oui, Bb |')
w('')
w('Pour ajouter ou corriger une tonalité : me dire « n° X = Bb » ; rien d\'autre ne change.\n')
w('## Différences entre le livre imprimé et le PDF\n')
w('Décisions de Josué du 17 décembre 2026 : le livre est suivi pour 57, 67, 167, 171 et 180 ; pour 18, « thrones » est gardé (coquille d\'imprimeur). Corrections enregistrées dans `tools/ImportChristianHymnal/book_corrections.json`.\n')
w('| N° | Titre | Où | Livre imprimé | PDF | Projeté |')
w('|---|---|---|---|---|---|')
for n, ds in sorted(diffs.items()):
    if n in (111, 148):
        continue  # the em dash is in the PDF; the agents' viewer showed it as a broken character
    for d in ds:
        w(f'| {n} | {by[n]["title"]} | {d["where"]} | {d["book"]} | {d["reference"]} | {"PDF" if n == 18 else "**livre**"} |'.replace('\n', ' '))
w('')
w('Remarques :')
w('- **180 CLOSE TO THEE** : 3 couplets de 8 lignes comme dans le livre, sans CHORUS séparé ; chaque couplet finit par ses propres lignes de refrain.')
w('- **18** : « thornes » dans le livre est une coquille ; « thrones » est projeté.')
w('- **66 et 90** : tonalité laissée vide jusqu\'à ta vérification dans le livre.')
w('- 111 et 148 : les tirets longs (« balance—What Then? », « Almost—but lost! ») sont bien dans le PDF et projetés correctement.\n')
w('## Parties non vérifiées sur les photos\n')
for n, notes in sorted({int(a): b for a, b in k['partial'].items()}.items()):
    w(f'- {n} {by[n]["title"]} : {"; ".join(notes)}')
w(f'- Non photographiés ({len(unseen)}) : ' + ', '.join(f'{n}' for n in sorted(unseen)) + '. Texte du PDF importé, sans tonalité. Une photo de ces pages me permettrait d\'ajouter leurs tonalités.\n')
w('## Tous les chants\n')
w('| N° | Titre | Tonalité | Refrain | Couplets |')
w('|---|---|---|---|---|')
for s in songs:
    n = s['number']
    v = sum(1 for st in s['stanzas'] if st['kind'] == 'verse')
    c = 'oui' if any(st['kind'] == 'chorus' for st in s['stanzas']) else '—'
    key = keys.get(n) or ('? (à vérifier)' if n in unsure else 'aucune imprimée' if n in none else '— (pas de photo)' if n in unseen else '—')
    w(f'| {n} | {s["title"]} | {key} | {c} | {v} |')
open(r'E:\My Projects\MessageFlow\docs\HYMNAL_REVIEW.md', 'w', encoding='utf-8').write('\n'.join(L) + '\n')
print('written', len(L))
