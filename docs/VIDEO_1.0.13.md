# Video in MessageFlow 1.0.13 (phase 7)

## What changed
- WPF `MediaElement` is gone. Videos are decoded by **LibVLC 3.0.24** (LibVLCSharp 3.10.2, 64-bit libraries only, in `libvlc\win-x64`) into memory and drawn as a WPF picture: no native window, so the black / logo screens, themes and the operator preview keep working over it.
- **Decoded once.** Selecting a video in the free page preloads it (`VideoHub`): first picture buffered, paused, silent. The operator sees a **"Ready"** light (orange "Loading…" before), a still picture renewed about once a second, position / length, play / pause / seek / volume / loop. Projecting hands **the same decoder** to the projector, which plays it with sound. The projector switches only when the first picture is there: **no black start**; until then the congregation keeps seeing what was there.
- **Hardware decoding first, software fallback** when hardware fails, gives no picture within 4 s, or gives a first picture made of flat green blocks.
- **Broken file:** clear message ("this video cannot be played"); the projector goes back to the previous text or picture page (or the library content). A file that never opens is caught after 10 s.
- **"Optimise the video"** appears for a difficult file (HEVC/iPhone, VP9, AV1, more than 30 fps, larger than 1080p, more than 15 Mbit/s): H.264 High 4.1, at most 1920x1080 (never enlarged, upright), 30 fps, AAC 192k stereo, with progress and Cancel. The original file is never changed; the page then uses the copy. It runs `ffmpeg\ffmpeg.exe`, shipped by the installer (FFmpeg GPL, separate program; see NOTICE.md).

## Check (`tools/VideoCheck`, report in `E:\Cache\mf\video\video-check.txt`)
Generated clips, each with noise on every picture (any flat 16x16 block would be an artefact):

| Clip | Hardware | Software | Optimised |
|---|---|---|---|
| H.264 1080p30, 147 Mbit/s | ready 0.2–0.7 s, clean | clean | 8.9 Mbit/s, clean |
| HEVC 10-bit 1080p60 40 Mbit/s (iPhone-like, .mov hvc1) | ready 0.25 s, clean | clean | H.264 1080p30, clean |
| H.264 4K60 60 Mbit/s | ready 0.35–0.45 s, clean, 1920x1080 | clean | H.264 1080p30, clean |
| Portrait 1080x1920 | 608x1080 upright | clean | clean |
| Phone with 90° rotation flag | 608x1080 upright | clean | clean |
| Random bytes / truncated file | fails cleanly in 0.2–0.5 s | | |

- Every playable clip: first picture buffered and held until Play, normal speed, seek, no green or grey blocks, hardware and software pictures alike.
- Forced fallback (hardware limit 1 ms): software takes over, clean picture.
- WPF surface: picture shown = picture decoded (100 % of pixels), still frame available.
- Cancelling a conversion leaves no file.
- `test-videos\` does not exist, but a real phone clip was found next to the hymnal photos (`WhatsApp Video 2026-12-14 at 8.57.25 PM.mp4`, H.264 464x832 portrait, 30 fps): ready in 0.1 s in hardware and software, shown at its own size (never enlarged), hardware and software pictures alike, saved picture checked by eye (sharp, upright, right colours). An iPhone HEVC original straight from the camera is still to be tried on the TV test.
- Two LibVLC crashes during development (a parsed `Media` released at once while LibVLC's parser still used it; reads during disposal) were fixed; the last three full runs had none.
