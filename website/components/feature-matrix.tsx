"use client";

import { useI18n } from "@/components/language-provider";
import { localeHtmlLang, type Locale } from "@/lib/i18n";
import { site } from "@/lib/site";

const languages = ["en", "fr", "sw"] as const;

export function FeatureMatrix() {
  const { t, locale } = useI18n();
  const table = t.features.table;
  const count = (value: number) => new Intl.NumberFormat(localeHtmlLang[locale as Locale]).format(value);
  const { library } = site;
  const rows: { label: string; note?: string; cells: (string | null)[] }[] = [
    { label: table.branham, cells: languages.map((lang) => count(library.branham[lang])) },
    { label: table.frank, note: table.frankNote, cells: [count(library.frank.en), count(library.frank.fr), null] },
    { label: table.bible, cells: languages.map((lang) => library.bibles[lang]) },
    { label: table.songs, cells: languages.map((lang) => count(library.songs[lang])) },
    { label: table.hymnal, note: table.hymnalNote, cells: [count(library.hymnal), null, null] },
  ];

  return (
    <section id="library" className="scroll-mt-16 border-t border-line bg-surface">
      <div className="mx-auto grid max-w-6xl gap-10 px-4 py-16 sm:px-8 sm:py-24 lg:grid-cols-12">
        <div className="lg:col-span-4">
          <h2 className="text-balance text-[2rem] leading-[1.1] text-ink sm:text-[2.6rem]">{t.features.title}</h2>
          <p className="mt-4 text-[16px] leading-7 text-ink-secondary sm:text-[17px]">{t.features.lead}</p>
          <ul className="mt-8 space-y-5">
            {t.features.items.map((item) => (
              <li key={item.title}>
                <h3 className="text-[1.05rem] text-ink">{item.title}</h3>
                <p className="mt-1 text-[15px] leading-6 text-ink-secondary">{item.body}</p>
              </li>
            ))}
          </ul>
        </div>
        <div className="relative overflow-x-auto rounded-[14px] border border-line bg-card lg:col-span-8 lg:self-start">
          <table className="w-full min-w-[36rem] border-collapse text-left text-[15px]">
            <caption className="sr-only">{table.caption}</caption>
            <thead>
              <tr className="border-b border-line">
                <th scope="col" className="px-5 py-4">
                  <span className="sr-only">{table.caption}</span>
                </th>
                {languages.map((lang) => (
                  <th key={lang} scope="col" className="px-5 py-4 text-[14px] font-semibold text-ink">
                    {table.columns[lang]}
                  </th>
                ))}
              </tr>
            </thead>
            <tbody>
              {rows.map((row) => (
                <tr key={row.label} className="border-b border-line last:border-b-0">
                  <th scope="row" className="px-5 py-4 align-top font-medium text-ink">
                    {row.label}
                    {row.note ? <span className="mt-0.5 block text-[13px] font-normal leading-5 text-ink-muted">{row.note}</span> : null}
                  </th>
                  {row.cells.map((cell, index) => (
                    <td key={languages[index]} className="px-5 py-4 align-top tabular-nums text-ink-secondary">
                      {cell ?? (
                        <>
                          <span aria-hidden="true" className="text-line-strong">
                            —
                          </span>
                          <span className="sr-only">{table.notAvailable}</span>
                        </>
                      )}
                    </td>
                  ))}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>
    </section>
  );
}
