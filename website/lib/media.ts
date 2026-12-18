// Real captures of the Windows app, version 1.0.13 (18 Dec 2026), converted to WebP.
// Only the Windows title bar and taskbar are left out; the app pixels are not retouched.
export const screens = {
  bible: { src: "/screens/1013/bible-chapter.webp", width: 1456, height: 731 },
  hymnal: { src: "/screens/1013/hymnal.webp", width: 1456, height: 731 },
  editor: { src: "/screens/1013/song-editor.webp", width: 1385, height: 666 },
  projected: { src: "/screens/1013/already-projected.webp", width: 1456, height: 731 },
  settings: { src: "/screens/1013/settings.webp", width: 1456, height: 731 },
} as const;

export type ScreenKey = keyof typeof screens;

/** Order of the walkthrough, the same as the demo video. */
export const walkthroughOrder: readonly ScreenKey[] = ["bible", "hymnal", "editor", "projected", "settings"];

export const videos = {
  en: { src: "/videos/messageflow-demo-en.mp4", poster: "/videos/poster-en.jpg" },
  fr: { src: "/videos/messageflow-demo-fr.mp4", poster: "/videos/poster-fr.jpg" },
} as const;
