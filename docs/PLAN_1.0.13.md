# MessageFlow 1.0.13 — Plan

Written 14 December 2026, after a failed Sunday in church. Every future session follows this plan.

- Branch: `fix/1.0.13`, created from `main` (main = 1.0.12).
- **Feature freeze**: only the items below. Nothing else goes into 1.0.13.
- **One phase at a time.** Stop at the end of each phase and wait for Josué before starting the next.
- Reports to Josué: in French, short. No long test series.

## Phases

### 0. Setup
Branch `fix/1.0.13`, this plan committed.

### 1. Accuracy audit (read-only)
Prove that the text MessageFlow projects is exactly the text of the source PDFs.
- Find where each library came from (Brother Branham EN/FR/SW, Brother Frank EN/FR including the new broadcast transcriptions in `E:\bro frank transcripts\Retransmissions\`). List the source folders.
- For each source and language: random sample of 40 documents (fixed seed). Compare EVERY database paragraph with the text extracted from its PDF (`pdftotext`), ignoring only line breaks and repeated spaces. Also check paragraph numbers against the PDF, and title/date/code.
- Report per source/language: documents checked, paragraphs checked, identical, different, missing, merged or split paragraphs, wrong numbering. For each kind of difference: 2 short examples (one line each) and the likely cause (headers/footers, page numbers, hyphenation, side boxes, ligatures…).
- Output: `docs\ACCURACY_AUDIT_1.0.13.md`. No fix in this phase. The DB SHA-256 must not change.
- Final line of the report: "PHASE 1 TERMINÉE", then wait.

### 1b. Text corrections from the PDFs
Decided by Josué on 14 December 2026, after the Phase 1 audit. The PDF is the only source: never guess, never retype, never use AI wording.
- Back up `database\messageflow.db` first (`E:\Cache\mf\backup\`), and note the old and new SHA-256.
- Typography: restore the exact characters of the PDFs (’ ‘ “ ” — – … and spaces, including the French space before : ; ! ? and inside « », and "13:8" not "13: 8"). Search stays tolerant: these characters are normalised ONLY in the search index and the query. The display-time French no-break space logic keeps working.
- Fix defects 1 to 6 of `ACCURACY_AUDIT_1.0.13.md` from the PDFs, in the whole library: page numbers splitting paragraphs and words (Brother Frank English publications), printer marks, running heads and titles glued to the text, lost numbers, lost dashes, French Q&A numbering following the PDF (the book header is not a paragraph).
- CL-2009-04 (unreadable font): no OCR, no guessing. Mark it "à vérifier", hide it from search and projection, list it for Josué.
- Rebuild the search index; `PRAGMA integrity_check` and the FTS integrity-check must be ok. Re-run the Phase 1 audit on the same sample (same seed) and report the new percentages.
- Unit tests only (`dotnet test`). Commit, do not push.

### 1c. Missing text (decision of Josué after the 1b check)
Source = the PDFs only; never guess. Back up the database first and note old/new SHA-256.
1. Complete the truncated sermons FRN64-0417 (§268–271), FRN60-0402 and SWA60-0402 (end of §160, §161–162), keeping the PDF paragraph numbers; remove only page furniture.
2. Restore the real missing words found by the check (50-0808 "evening,", SWA60-0301, SWA63-1117, SWA60-1206, lost list numbers, congregation answers, lost paragraph endings).
3. Brother Frank tables and map legend (CL-1992-12, CL-2011-05, CL-2018-04): their text in PDF reading order, row by row, as readable paragraphs; no invented words or labels.
4. Numbers with a stray space ("11, 000"): fixed only where the PDF prints the number without the space.
5. 64-0205 §4 glued words split exactly as in the PDF.
6. Search the whole library for the same truncation (last database paragraph number lower than the PDF's, or a last paragraph cut where the PDF continues) and fix it the same way.
7. docs/TEXT_ADDED_1.0.13.md lists every addition for proofreading.
8. Search index rebuilt, integrity checks ok, unit tests, audit re-run on the same sample, commit (no push).

### 2. Projection
- One uniform layout everywhere (sermons, Bible, songs): centred, large, readable from the back of the room.
- Short text: big but not oversized.
- ONLY text that would overflow is reduced automatically, just enough to fit, never below a readable minimum; otherwise it is split into pages.
- Size buttons S/M/L/XL really change the size, and the choice is saved.
- Choosing and saving a theme works for every theme (today only Black/White work).

### 3. Sermon search (Brother Branham and Brother Frank, EN/FR/SW)
- **Level 1, main bar**: type a phrase heard in church (approximate, typos, missing words, dates in words or digits) → list of SERMONS containing it, best first (words in order first). Each result: title, date, number of hits, one excerpt where only the matched phrase is highlighted.
- **Level 2, inside an open sermon**: second bar → exact paragraphs (e.g. "3 results: §12, §45, §88"). Typing a number goes to that paragraph.
- Enter projects. Arrows = next/previous paragraph. The operator sees the next paragraph in advance.
- Nothing changes on the church screen until Enter.
- No more "everything highlighted".

### 4. Bible search, same model
- Choose a book (optionally a chapter), then a bar "search in 1 Samuel" / "in 1 Samuel 1" → all matching verses, grouped by chapter, typo tolerant.
- No book chosen = whole Bible.
- Remove the All Bible / Old Testament / New Testament chips.
- Same search engine as sermons.

### 5. Simplify
- One single language selector, away from keyboard navigation (remove the Menus/Content double menu).
- Admin hidden behind a PIN (Josué + delegated brothers).
- Operators only see a small safe "Settings": projector screen, logo, default size, theme.
- Remove library import tools from the operator UI.

### 6. "Already projected" column
- Today's service only.
- Click opens in preview without touching the church screen; Enter re-projects.
- Pin with a star.

### 7. Video
- Replace WPF MediaElement by LibVLCSharp.
- Decode once, on the projector.
- Preload (buffer) with a "Ready" light before projecting; no black start.
- Software decoding fallback.
- "Optimise video" converts difficult files (iPhone HEVC, high bitrate) to H.264 1080p30.

### 8. The Christian Hymnal import
- From scans: number, title, key, verses; chorus repeated after every verse.
- Josué proofreads.

### 9. Stability and rehearsal
On the church PC with a real second screen (HDMI TV), in EN, FR and SW.

### 10. Release 1.0.13

## Global rules
- Never alter sermon, Bible or song text.
- Every phase is checked in EN, FR and SW, on two screens.
- Artefacts and logs go to `E:\Cache\mf\`.
- Memory: start heavy jobs only above 700 MB available, pause under 500 MB, stop only under 300 MB for 3 minutes.
- Commits end with: `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`

## Progress
| Phase | State |
|---|---|
| 0 Setup | done |
| 1 Accuracy audit | done (docs/ACCURACY_AUDIT_1.0.13.md) |
| 1b Text corrections | done (docs/ACCURACY_AUDIT_1.0.13.md, section Phase 1b) |
| 1c Missing text | done (docs/TEXT_ADDED_1.0.13.md, docs/ACCURACY_AUDIT_1.0.13.md section Phase 1c) |
| 2 Projection | done (docs/PROJECTION_1.0.13.md; paragraphs re-split in docs/ACCURACY_AUDIT_1.0.13.md) |
| 3 Sermon search | done (docs/SEARCH_1.0.13.md) |
| 4 Bible search | done |
| 5 Simplify | done (Settings, admin PIN) |
| 6 Already projected | done |
| 7 Video | done (docs/VIDEO_1.0.13.md) |
| 8 Christian Hymnal | done (docs/HYMNAL_REVIEW.md, waiting for Josué's proofreading) |
| 9 Rehearsal | test installer and docs/TEST_TV_1.0.13.md ready, waiting for Josué's test on the TV |
| 10 Release | not started |
