"use client";

import { BrandLogo } from "@/components/brand-logo";
import { DownloadButton } from "@/components/download-button";
import { useI18n } from "@/components/language-provider";
import { interpolate, localizedSize } from "@/lib/i18n";
import { site } from "@/lib/site";

export function CtaBand() {
  const { t, locale } = useI18n();

  return (
    <section className="border-t border-line bg-surface">
      <div className="mx-auto flex max-w-6xl flex-col items-start gap-8 px-4 py-16 sm:px-8 sm:py-20 md:flex-row md:items-center md:justify-between">
        <div className="flex items-start gap-5">
          <BrandLogo className="h-14 w-14 shrink-0" />
          <div>
            <h2 className="text-balance text-[1.8rem] leading-[1.15] text-ink sm:text-[2.2rem]">{t.cta.title}</h2>
            <p className="mt-3 max-w-xl text-pretty text-[16px] leading-7 text-ink-secondary">{t.cta.body}</p>
          </div>
        </div>
        <div className="flex w-full flex-col items-stretch gap-2 md:w-auto md:items-end">
          <DownloadButton size="lg" className="w-full md:w-auto" />
          <p className="text-[13px] text-ink-muted md:text-right">
            {interpolate(t.hero.downloadMeta, { version: site.version, size: localizedSize(locale, site.installerSize) })}
          </p>
        </div>
      </div>
    </section>
  );
}
