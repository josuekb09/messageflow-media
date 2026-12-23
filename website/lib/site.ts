const githubReleaseTag = "v1.0.14";

export const site = {
  name: "MessageFlow Media",
  tagline: "Sermon, Bible, and song projection for churches",
  description:
    "Free offline Windows software for church media teams. Search and project Brother Branham's sermons, Brother Frank's documents (English and French), the Bible, and songs in English, French, and Kiswahili.",
  url: "https://www.messageflow.tech",
  version: "1.0.14",
  releaseDate: "December 2026",
  // Same date as releaseDate, for month names in French and Kiswahili.
  releaseMonth: "2026-12",
  platform: "Windows 10 / 11",
  exeName: "MessageFlow.App.exe",
  githubReleaseTag,
  githubRepo: "josuekb09/messageflow-media",
  // The installer is deliberately served by GitHub Releases, not by the
  // website. Every Download for Windows button points to the latest PUBLISHED
  // release, never a draft; update the tag, version, size and SHA-256 with each one.
  downloadHref: "https://github.com/josuekb09/messageflow-media/releases/latest/download/MessageFlowMediaSetup.exe",
  installerSize: "708 MB", // 707,990,385 bytes
  // SHA-256 of MessageFlowMediaSetup.exe for this release (also in the GitHub release notes),
  // shown on the download page so a church can check its download.
  installerSha256: "85504FA3CD9D45F7B4D3087E2D607129D5E49B80FC7D9289627E2597FA600ECE",
  requiredFreeSpace: "3 GB",
  // The license of the app, as published in the repository.
  licenseHref: "https://github.com/josuekb09/messageflow-media/blob/main/LICENSE",
  // Counts in the bundled 1.0.14 database, as a church can see them in the app:
  // the hidden circular letter of April 2009 is left out (192 of 193), and the three
  // sermons stored twice (63-0126, FRN60-0522M, FRN65-1125) count once. English
  // Brother Frank: 16 books, 76 letters, 100 meetings; French: 700 meetings.
  library: {
    branham: { en: 1205, fr: 415, sw: 622 },
    frank: { en: 192, fr: 700 },
    bibles: {
      en: "King James Version (KJV)",
      fr: "Louis Segond 1910 (LSG)",
      sw: "Biblia Takatifu (SWHULB)",
    },
    songs: { en: 357, fr: 499, sw: 281 },
    // The Christian Hymnal (English), imported in 1.0.13 with the permission of its compiler.
    hymnal: 203,
  },
  // Original publisher of Brother Frank's documents. Links only, no endorsement implied.
  sources: {
    // Voice of God Recordings, publisher of Brother Branham's sermons.
    voiceOfGod: "https://branham.org/",
    website: "https://www.freie-volksmission.de/",
    broadcasts: "https://hub.freie-volksmission.de/transmissions/",
  },
  supportEmail: "kabuyatambwe03@gmail.com",
  ccEmail: "Paulinkabeya@gmail.com",
} as const;
