# Notice

MessageFlow Media is copyright (c) 2026 Josué Kabuya. All rights reserved. It is free for church use and is not for sale. The terms are in [LICENSE](LICENSE).

## Content

MessageFlow Media is a search and projection tool. The sermons, Bible translations, hymns and songs it contains belong to their authors and publishers. MessageFlow Media claims no rights over them:

- Brother Branham sermons: churches should respect Voice of God Recordings and the other owners. MessageFlow Media is not affiliated with or endorsed by Voice of God Recordings unless stated in writing.
- Brother Frank documents and broadcast transcriptions: published by Freie Volksmission Krefeld e.V. In a written reply to the author of MessageFlow Media, Freie Volksmission said that its aim is to spread the revealed Word of God throughout the world, that it does not interfere in the choice of software, and that it is enough to reference the original files on its website. MessageFlow Media is not affiliated with or endorsed by Freie Volksmission, and that reply is not presented here as anything more than what it says. Original sources: https://www.freie-volksmission.de/ and https://hub.freie-volksmission.de/transmissions/
- French hymns: from the "Recueil de cantiques français" of Tabernacle Dinanga. The reply from Freie Volksmission does not concern this hymnal; the hymns belong to their authors, translators and publishers.
- The Christian Hymnal: included with the permission of the church member who compiled it.
- Bibles: King James Version, Louis Segond 1910, Biblia Takatifu (SWHULB).

If a church has a concern about a text, it can use its own authorised content instead, and can write to us through www.messageflow.tech/feedback.

## Third-party components

- **LibVLC 3.0** and **LibVLCSharp** (VideoLAN, LGPL 2.1 or later) play videos on the projector. The unmodified libraries are in the `libvlc` folder; the license text is `licenses\LGPL-2.1.txt`. Source: https://www.videolan.org/vlc/download-sources.html and https://code.videolan.org/videolan/LibVLCSharp
- **FFmpeg** (`ffmpeg\ffmpeg.exe`, GPL version 3) is a separate program that MessageFlow starts only to prepare an easy copy of a video. Its license is in `ffmpeg\LICENSE.txt`, and its exact version and source code are named in `ffmpeg\README.txt`. Source: https://ffmpeg.org/download.html
- **Microsoft .NET libraries** (Microsoft.EntityFrameworkCore, Microsoft.Data.Sqlite, Microsoft.Extensions.*; MIT), **SQLitePCLRaw** (Apache 2.0, with SQLite, public domain) and **PdfPig** (Apache 2.0) are used by the app. Their licenses are in the `licenses` folder, listed in `licenses\README.txt`.
