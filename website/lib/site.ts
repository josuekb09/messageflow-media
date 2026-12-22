const githubReleaseTag = "v1.0.13";

export const site = {
  name: "MessageFlow Media",
  tagline: "Sermon, Bible, and song projection for churches",
  description:
    "Free offline Windows software for church media teams. Search and project Brother Branham's sermons, Brother Frank's documents (English and French), the Bible, and songs in English, French, and Kiswahili.",
  url: "https://www.messageflow.tech",
  version: "1.0.13",
  releaseDate: "December 2026",
  // Same date as releaseDate, for month names in French and Kiswahili.
  releaseMonth: "2026-12",
  platform: "Windows 10 / 11",
  exeName: "MessageFlow.App.exe",
  githubReleaseTag,
  githubRepo: "josuekb09/messageflow-media",
  // The installer is deliberately served by GitHub Releases, not by the
  // website. Every Download for Windows button points to the installer of
  // this exact release tag; update the tag, the version and the size below
  // with each release. The exact byte count lives only in the GitHub release
  // notes and the README.
  // Always the latest PUBLISHED release, so the button never points at a draft.
  // The license of the app, as published in the repository.
  licenseHref: "https://github.com/josuekb09/messageflow-media/blob/main/LICENSE",
  downloadHref: "https://github.com/josuekb09/messageflow-media/releases/latest/download/MessageFlowMediaSetup.exe",
  installerSize: "697 MB", // 696,956,406 bytes
  // SHA-256 of MessageFlowMediaSetup.exe for this release (also in the GitHub release notes),
  // shown on the download page so a church can check its download.
  installerSha256: "D3C8FADD919F7F136576D9D9CB35F0A15F110501C5EDF4ED6C75C780790AF4B8",
  requiredFreeSpace: "3 GB",
  // Counts in the bundled 1.0.13 database (same sermons, Bibles and songs as 1.0.12, plus The Christian Hymnal). Brother Frank documents exist in
  // English (148, of which 63 are new broadcast transcriptions) and French (700,
  // all new broadcast transcriptions); there are none in Kiswahili yet. The
  // Brother Branham counts include 3 English and 32 French broadcasts of his sermons.
  library: {
    branham: { en: 1206, fr: 416, sw: 622 },
    frank: { en: 148, fr: 700 },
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
