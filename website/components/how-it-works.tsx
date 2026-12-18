"use client";

import { useI18n } from "@/components/language-provider";
import { interpolate, localizedSize } from "@/lib/i18n";
import { site } from "@/lib/site";

export function HowItWorks() {
  const { t, locale } = useI18n();
  const sizes = {
    size: localizedSize(locale, site.installerSize),
    space: localizedSize(locale, site.requiredFreeSpace),
  };

  return (
    <section id="install" className="scroll-mt-16 border-t border-line bg-page">
      <div className="mx-auto max-w-6xl px-4 py-16 sm:px-8 sm:py-24">
        <div className="max-w-2xl">
          <h2 className="text-balance text-[2rem] leading-[1.1] text-ink sm:text-[2.6rem]">{t.install.title}</h2>
          <p className="mt-4 text-[16px] leading-7 text-ink-secondary sm:text-[17px]">{t.install.lead}</p>
        </div>
        <ol className="mt-12 grid gap-x-8 gap-y-10 sm:grid-cols-2 lg:grid-cols-4">
          {t.install.steps.map((step, index) => (
            <li key={step.n} className="relative">
              <div className="flex items-center gap-3">
                <span className="flex h-9 w-9 shrink-0 items-center justify-center rounded-full bg-accent text-[15px] font-semibold text-white">
                  {index + 1}
                </span>
                <span aria-hidden="true" className="hidden h-px flex-1 bg-line-strong lg:block" />
              </div>
              <h3 className="mt-5 text-[1.15rem] leading-tight text-ink">{step.title}</h3>
              <p className="mt-2 text-[15px] leading-7 text-ink-secondary">{interpolate(step.body, sizes)}</p>
            </li>
          ))}
        </ol>
      </div>
    </section>
  );
}
