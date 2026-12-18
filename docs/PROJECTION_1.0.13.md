# Projection 1.0.13 — Phase 2 report

15 December 2026, branch `fix/1.0.13`.

## Rule

One size rule for sermons, Bible and songs: base size from the screen height; never larger. Too long for the screen: reduced just enough, down to the readable minimum (0.65 × base). Still too long: cut into pages at sentence (song line) boundaries, each page at the largest size that needs no more pages. No word is ever cut and no character is ever changed. Operator sizes S / M / L / XL scale the base size and are remembered.

A "word" typed without spaces that cannot fit on one line at the readable minimum may break right after one of its inner punctuation marks (! . — , ; : ?), through an invisible break opportunity; the characters stay as stored.

## Whole-library check (`VerifyLibraryProjectionFit --whole-library --targeted`)

636,533 projectable items. Checked: all three screens (1920x1080, 1366x768, 1024x768) for the longest 10 % of every group, every song section and the 4,000 items of the timing test; 1920x1080 for a random 3 % (seed 1013) of the rest.

| Group | Items | Fit at base size | Reduced | Paginated | Overflow | Cut word | Text changed | Below minimum |
|---|---|---|---|---|---|---|---|---|
| Bible EN | 4,054 | 8,929 | 1,499 | 0 | 0 | 0 | 0 | 0 |
| Bible FR | 3,944 | 9,022 | 1,176 | 0 | 0 | 0 | 0 | 0 |
| Bible SW | 4,049 | 8,219 | 2,182 | 0 | 0 | 0 | 0 | 0 |
| Branham EN | 29,035 | 4,848 | 15,410 | 55,391 | 0 | 0 | 0 | 0 |
| Branham FR | 11,939 | 1,272 | 10,168 | 19,249 | 0 | 0 | 0 | 0 |
| Branham SW | 18,661 | 2,038 | 20,946 | 24,967 | 0 | 0 | 0 | 0 |
| Frank EN | 2,473 | 388 | 2,412 | 3,529 | 0 | 0 | 0 | 0 |
| Frank FR | 8,417 | 918 | 2,727 | 18,008 | 0 | 0 | 0 | 0 |
| Songs EN | 2,691 | 7,288 | 779 | 6 | 0 | 0 | 0 | 1 |
| Songs FR | 3,066 | 9,060 | 138 | 0 | 0 | 0 | 0 | 0 |
| Songs SW | 1,878 | 5,479 | 155 | 0 | 0 | 0 | 0 | 0 |
| **Total** | **90,207** | **57,461** | **57,592** | **121,150** | **0** | **0** | **0** | **1** |

Counts after "Items" are item × screen measurements (236,203 in all). Pages shown: 266,040. Real projection window: 0 failures. Time: 2 h 05 (4 threads, checkpointed, run as a detached process).

The one failure: "Christ Returneth", slide 3, at 1024x768 (33.5 px < 36), a refrain typed without spaces in the source PPTX. Fixed both ways, as Josué decided: the engine break above (unit test `A_run_together_word_breaks_after_its_inner_punctuation_and_stays_at_the_readable_minimum`), and the slide text replaced by the identical refrain of slides 7 and 9 (`docs/SONG_SOURCE_ISSUES.md`).

## Re-check of the items changed after the check

Christ Returneth (9 slides) and every paragraph of the re-split documents (FRN62-0318 parts 1 and 2, FRN59-0628E and the 14 documents split on the PDF indents, see `docs/ACCURACY_AUDIT_1.0.13.md`): 4,504 items, all three screens.

| Group | Items | Base | Reduced | Paginated | Overflow | Cut word | Text changed | Below minimum |
|---|---|---|---|---|---|---|---|---|
| Branham EN | 52 | 78 | 76 | 2 | 0 | 0 | 0 | 0 |
| Branham FR | 1,688 | 2,295 | 2,273 | 496 | 0 | 0 | 0 | 0 |
| Branham SW | 2,755 | 4,053 | 3,673 | 539 | 0 | 0 | 0 | 0 |
| Songs EN | 9 | 27 | 0 | 0 | 0 | 0 | 0 | 0 |
| **Total** | **4,504** | **6,453** | **6,022** | **1,037** | **0** | **0** | **0** | **0** |

RESULT: PASS.

## Database

`database/messageflow.db` SHA-256 `44fddc4a19cc8f623b52dfd6bdc9e56f3e05c93bcf79ff7f6f9756dd7eb815d2`: both search indexes rebuilt, FTS integrity checks and `PRAGMA integrity_check` ok, 539,236 paragraphs = 539,236 index rows.

## Tests

`dotnet test`: 291 passed, 0 failed (the phase 2 tree alone: 269 passed, 0 failed).

Gallery: `docs/projection-1.0.13/` (30 screenshots, `index.txt`).
