# Resume here: MessageFlow Media 1.0.14 (2026-12-22, end of the stabilization sprint)

Branch `fix/1.0.14`, local only (not pushed). French reports: `docs\FINAL_REPORT_1.0.14.md` (summary) and
`docs\PROGRESS_1.0.14.md` (detail of phases S1 to S12).

**Absolute rule: "Truth upon Truth". The original source is the only authority. No sermon, Bible or song text is
changed without Josué's explicit approval. No push, publication, deployment or email without Josué's word.**

To restart: `cd "E:\My Projects\MessageFlow"`, then `claude --resume 0ffa2252-dd90-4885-ad01-6c2c6edd511a`, and type
`Lis RESUME_HERE.md et reprends la 1.0.14.`

## State

- Technical work: done. Full suite 551/551 at `c0bdb75`; real-app checks in SW, EN and FR (3 runs per language used).
- Waiting for Josué:
  1. approval of the corrected library (`experimental.db`), then replacement of the main database
     (`docs\DATABASE_REPLACEMENT_1.0.14.md`, with rollback);
  2. decision on the 20 printed numbers left inside paragraphs (not applied, simulation only);
  3. two tests on a real second screen (Brother Frank EN, Bible SW), then his TV test (`docs\TEST_TV_1.0.14.md`).
- Installers not built: build commands in `docs\PROGRESS_1.0.14.md`, phase S11. Build only after step 1.
- Release notes `docs\RELEASE_NOTES_1.0.14.md`: the "closer to the printed books" section is between comments.
  Keep it only if the library is approved.
- This is the clean branch `release/1.0.14-clean`: the sermon images of `docs\projection-1.0.14` and
  `docs\titles-1.0.14` stay only on Josué's computer (branch `fix/1.0.14`); the repository is public.
- Known open point: in the test app, the preview of a 200 MB video restarts at 0 when its light copy is ready
  (EN run). The projected video is never replaced. To watch during the TV test.

## Since the stabilization sprint (2026-12-22, later)

- License page in both installers; LICENSE, NOTICE.md and third-party licenses in the app folder and in Settings > About.
- Website footer in three columns (product, original sources with weekly Krefeld transmissions, resources). Not deployed.
- Clean branch `release/1.0.14-clean` (one commit on the published main, no sermon images), worktree `E:\Cache\mf\clean-1014`. Not pushed.
- Full suite 559/559. Rehearsal TEST build with experimental.db succeeded in `E:\Cache\mf\inst-rehearsal` (not for distribution).

## Final implementation (2026-12-22, after Josué's approval)

- The 20 printed numbers are removed; the main database is now the corrected library `CA9E23DE…`. The 1.0.13 backup `75AFE0B2…` is kept.
- FINAL installer: `E:\MessageFlow Releases\1.0.14\MessageFlowMediaSetup.exe`, 707,976,466 bytes, SHA-256 `035BD90DC79C22E7A51DD596C7667A8D002E31E5E2B472B468B5D628274A16C0`.
- Waiting for Josué: his personal test (`docs\TEST_FINAL_1.0.14.md`), then his word to push `release/1.0.14-clean`, make the release draft and update the website.

## Correction after Josué's first test (2026-12-22)

- Fixed: cut last line on the projector, verses and song sections on several pages, "king" finding "kind"/"sing", weak highlight.
- Commits `2582a4d` (projection), `82cfe3a` (tracker), `7e678f7` (check tools), `8024359` (A+, highlight, Next/Previous Match). Suite 582. Database unchanged.
- **Current FINAL installer**: same folder, 707,990,073 bytes, SHA-256 `38AA6360312CB65C3A07888D3F4243966CDF1D5E72C4694110E793FCEAACABAE`. The one above (`035BD90D…`) is kept in `E:\MessageFlow Releases\1.0.14-rollback-035BD90D`.
- Safe point: branch `checkpoint/1.0.14-before-stabilization`.
- Josué tested on a real TV by HDMI (22 December): the main fixes work.
- Draft release `v1.0.14` on GitHub; the installer is sent by `E:\Cache\mf\upload.ps1` (detached, log `E:\Cache\mf\logs\upload.log`).
- Upload finished: the asset of the draft has the same SHA-256 as the local installer.
- 22 December, after the written reply from Freie Volksmission: `NOTICE.md`, README, release notes, `docs/PERMISSION_AND_CONTENT_NOTICE.md` and the site footer corrected. **`NOTICE.md` is built into the program, so the installer `38AA6360…` still carries the old text**: rebuild once, after the decision on the French hymnal, then new size and SHA-256 in the documents, the draft and the site.
- French hymnal of Tabernacle Dinanga (499 songs): rights not settled, separate question.
- Next, only on Josué's word: 1. push `release/1.0.14-clean` to `main`; 2. he publishes the draft (the tag is made on `main` at that moment); 3. merge `site-1.0.14` (worktree `E:\Cache\mf\site14`).

## Databases

| File | SHA-256 | What it is |
|---|---|---|
| `database\messageflow.db` | `CA9E23DE2279C5263882EC1B9E7247F3544B50DF3DD7B587CC39C73545998771` | Main database of 1.0.14 |
| `database\backups\messageflow_before_1.0.14_20261221.db` | `75AFE0B289E13EEC673D483E1614CC951BD85F938D0C71F989984669F196A76A` | Verified backup of 1.0.13 |
| `E:\Cache\mf\dbtest\import.db` | `EF49EC5FED6830A09A986E72D185207CFD00E4588147E0B60CCD44FF57025144` | Copy with the 45 documents |
| `E:\Cache\mf\dbtest\experimental.db` | `95CEE575A30A9376DA7B8B77A87E63EBE8F419C64C0D6F7A004C1AFC712E65F9` | `import.db` + approved corrections + printed numbers. Candidate used for the main database |

Private evidence (never in Git): `E:\MessageFlow Private\audit-1.0.14`. Do not empty `E:\Cache\mf`.

## Memory rule

8 GB RAM: one heavy job at a time, start above 700 MB free, pause under 500 MB. Jobs run with
`pwsh -NoProfile -File E:\Cache\mf\run.ps1 -Name <job>` (logs in `E:\Cache\mf\logs`).
