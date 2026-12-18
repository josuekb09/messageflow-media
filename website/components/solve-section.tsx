"use client";

import { useI18n } from "@/components/language-provider";

export function SolveSection() {
  const { t } = useI18n();

  return (
    <section id="solve" className="border-b border-line bg-page">
      <div className="mx-auto max-w-6xl px-4 py-14 sm:px-8 sm:py-16">
        <h2 className="sr-only">{t.solve.title}</h2>
        <div className="grid gap-10 md:grid-cols-3 md:gap-12">
          {t.solve.items.map((item) => (
            <div key={item.title} className="border-t-2 border-ink pt-5">
              <h3 className="text-[1.2rem] leading-tight text-ink">{item.title}</h3>
              <p className="mt-3 text-[15px] leading-7 text-ink-secondary">{item.body}</p>
            </div>
          ))}
        </div>
      </div>
    </section>
  );
}
