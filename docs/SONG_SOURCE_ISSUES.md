# Song source issues

Songs whose source file has a problem. MessageFlow shows song text exactly as the source file has it, so these songs are not changed in the database, except where Josué authorised a correction taken from the same source file (marked "Corrected"). Each one is listed here so that the source file can be fixed and imported again.

| Song | Database | Source file | Issue |
|---|---|---|---|
| 196. A LA CROIX AUX PIEDS DU MAITRE | Songs.Id 110, listed as English (`en`), 7 slides | `SONG PRESENTATION\196. A LA CROIX AUX PIEDS DU MAITRE.pptx` | The slides mix French and English: each French verse is followed by its English translation. The French text is missing accents in places ("maitre a genoux", "etre", "pres", "m'ote", "o choix", "ma tache"), while the chorus has them ("Maître", "A genoux j'ai fait"). The song is listed under English although most of it is French. |
| Christ Returneth (**Corrected**, slide 3) | Songs.Id 210 (`en`), SongSections.Id 6923 | `SONG PRESENTATION\9. WHEN I GET TO THE END OF THE WAY.pptx` | Slide 3 is typed without spaces or line breaks: `…how longEre we shout the glad song—Christreturneth!Hallelujah!Hallelujah!Amen.Hallelujah! Amen.` The run of 43 letters could not fit on a 1024x768 line at the readable minimum (33.5 px instead of 36). With Josué's authorisation (phase 2), slide 3 now holds the identical refrain of slides 7 and 9 of the same file (`O Lord Jesus, how long, how long / Ere we shout the glad song—Christ returneth! Hallelujah! / Hallelujah! Amen. / Hallelujah! Amen.`). Slide 5 has the same refrain with `Hallelujah!Hallelujah!` still joined (kept as is). Slides 2 and 6 also have joined words (`gloryTo`, `theangels`), kept as is. |

Found in phase 2 of 1.0.13 (the projection gallery, `docs/projection-1.0.13/05-EN-song-long.png`, and the whole-library check).

## Run-together words

Scan of all 162,491 song words (EN, FR, SW) for a "word" of more than 25 letters (spaces missing in the source): only Christ Returneth slide 3 (43 letters), now corrected. The longest left are 17 to 22 letters, all short enough for every screen, and none was changed:

| Letters | Song | Slide | Word |
|---|---|---|---|
| 22 | Mutu wa masikitiko (sw, 2815) | Couplet - Slide 1 | `ALIYETUKUFILIA!HALELUYA,` |
| 22 | MATENDO YA MUNGU (sw, 2802) | Couplet - Slide 3 | `linalonifaa::U’lichagulie` |
| 21 | NI NEEMA YA KUNISHANGAZA (sw, 2844) | Couplet - Slide 3 | `alinichunga,hataniacha` |
| 20 | SEMA NA ROHO YANGU (sw, 2904) | Couplet - Slide 5 | `zamani,uniyafahamishe` |
| 20 | NIKUTAMU SANA KWANGU (sw, 2851) | Couplet - Slides 2, 4, 6, 8 | `YESU,NINAAMINI,NINAJUA` |
| 20 | Christ Returneth (en, 210) | Slide 5 | `Hallelujah!Hallelujah!` |
| 19 | WAITING AND WATCHING (en, 272) | Slide 2 | `deepening,twilight,it` |
| 18 | NINAKUKARIBIA EE BWANA WA MAPENDO (sw, 2874) | Couplet - Slide 2 | `zotewanasimamahapa` |
| 18 | MUKALENGA (en, 258) | Slide 8 | `kukutambaBukokeshi` |

The projection engine also no longer needs a source fix for such a word: when a run-together "word" cannot fit on a line at the readable minimum, the line may break right after one of its inner punctuation marks (! . — , ; : ?), through an invisible break opportunity; every character stays as stored.
