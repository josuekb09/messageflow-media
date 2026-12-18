"use client";

import { useState } from "react";
import { useI18n } from "@/components/language-provider";
import { videos } from "@/lib/media";

type VideoLang = keyof typeof videos;

export function VideoSection() {
  const { t, locale } = useI18n();
  // Follows the site language until the visitor picks a narration.
  const [chosen, setLang] = useState<VideoLang | null>(null);
  const lang: VideoLang = chosen ?? (locale === "fr" ? "fr" : "en");

  const video = videos[lang];

  return (
    <section id="video" className="scroll-mt-16 bg-night text-night-ink">
      <div className="mx-auto max-w-6xl px-4 py-16 sm:px-8 sm:py-24">
        <div className="flex flex-col gap-6 sm:flex-row sm:items-end sm:justify-between">
          <div className="max-w-2xl">
            <h2 className="text-balance text-[2rem] leading-[1.1] text-white sm:text-[2.6rem]">{t.video.title}</h2>
            <p className="mt-4 text-pretty text-[16px] leading-7 text-night-muted sm:text-[17px]">{t.video.lead}</p>
          </div>
          <div role="group" aria-label={t.video.narration} className="flex items-center gap-3">
            <span className="text-[13px] text-night-muted">{t.video.narration}</span>
            <div className="inline-flex rounded-[10px] border border-night-line p-0.5">
              {(["en", "fr"] as const).map((code) => (
                <button
                  key={code}
                  type="button"
                  aria-pressed={lang === code}
                  onClick={() => setLang(code)}
                  className={`rounded-[8px] px-3 py-1.5 text-[13px] font-medium transition-colors ${
                    lang === code ? "bg-white text-ink" : "text-night-muted hover:text-white"
                  }`}
                >
                  {code === "en" ? "English" : "Français"}
                </button>
              ))}
            </div>
          </div>
        </div>
        <div className="mt-10 overflow-hidden rounded-[14px] border border-night-line bg-black">
          <video
            key={video.src}
            className="block aspect-video w-full"
            controls
            preload="metadata"
            playsInline
            poster={video.poster}
            lang={lang}
          >
            <source src={video.src} type="video/mp4" />
            {t.video.unsupported}
          </video>
        </div>
      </div>
    </section>
  );
}
