# MessageFlow Media

I serve on the media desk at church. I built MessageFlow Media so that what the congregation reads on the screen is exactly what the minister reads from the book: same words, same paragraph number, in English, French or Kiswahili.

It is free Windows software for the operator. Search a sermon, a Bible verse or a song, press `Ctrl+P`, and it is on the projector. Everything works offline.

**Current version: 1.0.14** (December 2026). Free for church use, not for sale.

- Website and download: [www.messageflow.tech](https://www.messageflow.tech)
- Watch the 90-second demo: [www.messageflow.tech/#video](https://www.messageflow.tech/#video)
- Report a problem: [www.messageflow.tech/feedback](https://www.messageflow.tech/feedback)

## What's new in 1.0.14

- **Large text for everything**: verses, sermons, books and songs take the largest size that fits the projector. A verse or a song section is always whole on one screen; long sermon paragraphs are cut into pages.
- **The size never changes in front of the congregation.** A- and A+ act on the next slide only.
- **Settings is always visible**, in the top bar.
- **45 more Brother Frank documents in English**, "Traditional Christianity" included.

## What's new in 1.0.13

- **Search inside one Bible book or chapter.** Type `1 Thessalonians 4`, click "Search a phrase in…", and type the words you heard.
- **The Christian Hymnal**: 203 hymns, word for word from the printed book, with the key for the musicians.
- **Your church's own songs.** Type or paste the words, see the projection live, save. They stay on your computer and survive updates.
- **Already projected**: everything shown today gets a ✓ and the time. The list empties itself for the next service, or with the "New service" button.
- **Songs fill the screen**, and nothing is ever cut at the bottom.
- **Smoother videos**, and a PIN to keep the administration away from curious hands.
- **One logo everywhere.**

Every version is described in [RELEASE_NOTES.md](RELEASE_NOTES.md).

## What's in the library

| | English | French | Kiswahili |
|---|---|---|---|
| Brother Branham sermons | 1,206 | 416 | 622 |
| Brother Frank documents | 192 | 700 | – |
| Bible | King James Version | Louis Segond 1910 | Biblia Takatifu (SWHULB) |
| Songs | 357 | 499 | 281 |
| The Christian Hymnal | 203 | – | – |

The text comes from the source books and PDFs and is checked against them. When the source says something, the app says exactly that. How we check it: [docs/SOURCE_ACCURACY_AUDIT.md](docs/SOURCE_ACCURACY_AUDIT.md).

## Install

You need Windows 10 or 11 (64-bit) and about 3 GB of free space.

1. Download `MessageFlowMediaSetup.exe` from [www.messageflow.tech/download](https://www.messageflow.tech/download).
2. Run it. If Windows shows a blue warning, click **More info**, then **Run anyway**.
3. Keep the suggested folder (avoid OneDrive folders such as Documents).
4. Open **MessageFlow Media**, choose your language, search, and press `Ctrl+P`.

To check your download, run `Get-FileHash .\MessageFlowMediaSetup.exe` in PowerShell and compare it with the SHA-256 on the download page.

## Connect the projector or TV

1. Plug in the projector or TV.
2. Press `Win+P` and choose **Extend** (not Duplicate).
3. In MessageFlow, open **Settings** and pick the projector screen.

If the cable is pulled out during the service, the projection moves back to a window on the computer, and returns to the projector when it is plugged in again.

## Known limitations

- Two pairs of French sermons have the same text, because the same sermon is in the library twice (for example "L'adoption").
- Paragraph 1 of "Why Are People So Tossed About" (56-0101) starts with a glued heading.
- Some Brother Frank circular letters with side boxes or tables can still have paragraphs out of order.
- A very large video projected before its "Optimise the video" copy is finished can stutter.
- The keys of hymns 66 and 90 are not shown: they cannot be read in the book.

## Free church use

MessageFlow Media is free and stays free. You may install it on any church computer and share the official installer with other churches. You may not sell it, charge for it, use it for fundraising, modify it, or publish it under another name. The full terms are in [LICENSE](LICENSE).

The sermons, Bibles and songs belong to their authors and publishers. The original files of Brother Frank's documents are published by Freie Volksmission Krefeld: [website](https://www.freie-volksmission.de/) and [broadcasts](https://hub.freie-volksmission.de/transmissions/). MessageFlow Media is not affiliated with or endorsed by Voice of God Recordings or Freie Volksmission. The sources are described in [NOTICE.md](NOTICE.md).

## Contact

Write through [www.messageflow.tech/feedback](https://www.messageflow.tech/feedback). If the app did not start, attach `logs\app-startup.log` from the install folder.

---

## For developers

This code is not open source. It is private to the author (see [LICENSE](LICENSE)).

```powershell
dotnet build MessageFlow.sln -c Release
dotnet run --project src\MessageFlow.App
```

```text
src/        WPF app, search, data, importer
tests/      automated tests
tools/      importers, audits, installer scripts
website/    www.messageflow.tech (Next.js, deployed by Vercel from main, root directory "website")
docs/       release guide, audits, privacy policy, content notice
database/   local SQLite library (not in git)
```

The installer is attached to GitHub Releases; it is never committed to git.
