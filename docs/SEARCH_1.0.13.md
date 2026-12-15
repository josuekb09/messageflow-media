# Sermon search 1.0.13 — Phase 3 report

15 December 2026, branch `fix/1.0.13`.

## What the operator gets

- **Main search bar**: a phrase heard in church gives the sermons holding it, best first. Typing errors (1 per word, 2 for long words), a missing word, accents and numbers in words or digits ("nineteen sixty-three" = 1963, EN/FR/SW) are allowed; the words in the order typed rank first. Only the phrase found is highlighted in the excerpt. Brother Branham and Brother Frank stay separate (author filter), EN/FR/SW by the language filter. Codes ("65-1127", "CL-2005-09") and "title 12" still use the earlier search.
- **Find bar inside an open sermon**: a phrase lists the exact paragraphs holding it, in the order of the sermon ("§12, §45, §88"); a number (or §12) goes to that paragraph.
- **Keys**: Enter projects the paragraph found (also Enter in the paragraph list); Down / Up (Shift+Enter) move to the next / previous paragraph found.
- **Preview**: the start of the next paragraph is shown under the current one.

Code: `src/MessageFlow.Search/PhraseMatcher.cs`, `NumberWords.cs`, `SermonPhraseSearch.cs`; tests `tests/MessageFlow.Tests/SermonPhraseSearchTests.cs`. NeedsReview documents (CL-2009-04) are never returned.

## Real phrases from the database

Ten phrases of 7 words per language, taken from random paragraphs (EN and FR: 7 Branham + 3 Frank; SW: 10 Branham, the library has no Brother Frank text in Swahili), searched as read, with a typing error, or with a word missing. Pass: the source sermon in the first 3.

| Language | Rank 1 | Rank 2–3 | Not found | Time per search |
|---|---|---|---|---|
| EN | 10 | 0 | 0 | 0.3–1.9 s |
| FR | 10 | 0 | 0 | 0.6–1.4 s |
| SW | 9 | 1 | 0 | 0.5–4.4 s (first search, cold) |

The rank 3: "usiku wa leo Bwana ya kwamba Wewe" (common prayer words) -> Kumwamsha Yesu.

```
en Branham as read        rank  1 of  60,   890 ms: "just as coolly and placed everything to" -> Testimony VGR
en Branham typing error   rank  1 of  48,   899 ms: "a sercetary But the prayer cloth I" -> Jehovah Jireh VGR
en Branham word missing   rank  1 of  60,  1660 ms: "thsoe who do want to see" -> Who Is This VGR
en Branham as read        rank  1 of  60,   971 ms: "know that He is near and He" -> Gods Wrapped Gift VGR
en Branham typing error   rank  1 of  60,  1937 ms: "the Bride brnigs forth on the Word" -> The Spoken Word Is The Original Seed VGR
en Branham word missing   rank  1 of  60,   578 ms: "missing every day the earth that" -> The World Is Falling Apart VGR
en Branham as read        rank  1 of  27,  1396 ms: "wants to know Now about putting hair" -> Questions And Answers 2 VGR
en Frank typing error   rank  1 of   1,   937 ms: "big schools hatched out inucbators of their" -> Circular Letter - October 1995
en Frank word missing   rank  1 of   2,   316 ms: "balcony the dining the two nusreries" -> Circular Letter - October 2019
en Frank as read        rank  1 of  60,   723 ms: "There we are told of the Lord’s" -> “God’s whole Plan of Salvation!” Part 2 (1991-05-12, Bremen)
fr Branham as read        rank  1 of  21,  1331 ms: "marchez en Christ marchez avec Lui Ne" -> Il Jura par Lui-Même
fr Branham typing error   rank  1 of  35,   952 ms: "qui disait  Pourquoi plueres-tu Il se tenait" -> Je Sais que Mon Rédempteur Est Vivant
fr Branham word missing   rank  1 of  60,  1383 ms: "mais pas toute Parole L’gélise séduite" -> Les Dix Vierges et les Cent Quarante-Quatre Mille Juifs
fr Branham as read        rank  1 of  60,   703 ms: "Et quand j’ai été soulevé… Et il" -> L'opprobre Àcause de la Parole
fr Branham typing error   rank  1 of  27,   929 ms: "Segineur couvrira la terre comme les eaux" -> Le Pardon
fr Branham word missing   rank  1 of  60,   636 ms: "milles en votiure ce dont nous" -> Le Chef-D'œuvre
fr Branham as read        rank  1 of  60,   804 ms: "trouvaient là J’ai dit à Frère Roy" -> Les Œuvres Sont la Foi Exprimée
fr Frank typing error   rank  1 of   4,  1222 ms: "parole à Moïse Vous allez me padronner" -> La récompense est fondée sur la foi aux promesses et sur l’obéissance (1982-01-06, Krefeld)
fr Frank word missing   rank  1 of  60,   618 ms: "la Parole et téomignage qu’ils avaient" -> Réunion Mensuelle de Zürich «Le Jour du Seigneur vient comme un voleur dans la nuit!» (1 Thessaloniciens 5:1-28) (1987-01-28, Krefeld)
fr Frank as read        rank  1 of  60,  1008 ms: "est lié tous ceux qui sont liés" -> L’accomplissement des prophéties Bibliques dans notre temps (2016-06-04, Krefeld)
sw Branham as read        rank  1 of  60,  4356 ms: "Kwake hata atakapoita kutoka miongoni mwa wafu" -> Mkombozi Wangu Yu Hai
sw Branham typing error   rank  1 of  24,  2173 ms: "maoni Yake kwa jamii ya biandamu kusamehe" -> Kuishi, Kufa, Kuzikwa Kufufuka, Kuja
sw Branham word missing   rank  1 of   1,  2150 ms: "ukibisha nan—ataka ule nami Inua mkono" -> Ibrahimu
sw Branham as read        rank  1 of  41,  1209 ms: "kote mkafundishe Injili Yeye alisema mkahubiri Injili" -> Alama ya Mnyama na Muhuri wa Mungu
sw Branham typing error   rank  1 of  60,   473 ms: "maimlioni na mamilioni na mamilioni ya dola" -> Ushuhuda wa Shahidi wa Kweli
sw Branham word missing   rank  1 of  60,  1444 ms: "fulani mama huyu pale akmiwombea mama" -> Thibitisho na Ushahidi
sw Branham as read        rank  3 of  60,   957 ms: "usiku wa leo Bwana ya kwamba Wewe" -> Kumwamsha Yesu
sw Branham typing error   rank  1 of  18,  1329 ms: "Cho chote alcihosema Yesu Mungu alitimiza Hivyo" -> Imani Kamilifu
sw Branham word missing   rank  1 of  60,   790 ms: "leo Huku Roho yule alyiekuwa juu" -> Yehova-Yire
sw Branham as read        rank  1 of  10,   603 ms: "za watoto wao na kadhalika adui yetu" -> Watiwa Mafuta katika Wakati wa Mwisho
```

## Tests

`dotnet test`: 291 passed, 0 failed (22 new: phrase matcher, numbers EN/FR/SW, highlight, excerpt, find in sermon, and the 30 real phrases).
