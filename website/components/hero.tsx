"use client";

import { DownloadButton } from "@/components/download-button";
import { useI18n } from "@/components/language-provider";
import { ProjectionScreen } from "@/components/projection-screen";
import { interpolate, localizedSize } from "@/lib/i18n";
import { site } from "@/lib/site";

export function Hero() {
  const { t, locale } = useI18n();

  return (
    <section className="relative border-b border-line bg-page">
      <div className="mx-auto grid max-w-6xl items-center gap-12 px-4 pb-16 pt-12 sm:px-8 sm:pb-20 sm:pt-16 lg:grid-cols-[1fr_1fr] lg:gap-14 lg:pb-24 lg:pt-20">
        <div>
          <h1 className="text-balance text-[2.3rem] leading-[1.06] text-ink sm:text-[3rem] lg:text-[3.1rem]">
            {t.hero.title}
          </h1>
          <p className="mt-6 max-w-[34rem] text-pretty text-[17px] leading-[1.7] text-ink-secondary">{t.hero.subtitle}</p>
          <div className="mt-9 flex flex-col gap-3 sm:flex-row sm:items-center">
            <DownloadButton size="lg" className="w-full sm:w-auto" />
            <a
              href="#video"
              className="inline-flex h-12 items-center justify-center rounded-[10px] border border-line-strong px-5 text-[15px] font-medium text-ink transition-colors hover:border-ink-muted"
            >
              {t.hero.secondaryCta}
            </a>
          </div>
          <p className="mt-4 text-[13px] text-ink-muted">
            {interpolate(t.hero.downloadMeta, {
              version: site.version,
              size: localizedSize(locale, site.installerSize),
            })}
            {", "}
            {site.platform}
          </p>
          <p className="mt-6 max-w-[34rem] border-l-2 border-accent pl-4 text-pretty text-[14px] leading-6 text-ink-secondary">
            {interpolate(t.hero.whatsNew, { version: site.version })}
          </p>
        </div>
        <ProjectionScreen />
      </div>
    </section>
  );
}
