"use client";

import Link from "next/link";
import { BrandLogo } from "@/components/brand-logo";
import { useI18n } from "@/components/language-provider";
import { site } from "@/lib/site";

const linkClass = "transition-colors hover:text-ink";

function ExternalLink({ href, children }: { href: string; children: React.ReactNode }) {
  return (
    <a href={href} target="_blank" rel="noopener noreferrer" className={linkClass}>
      {children}
    </a>
  );
}

// 1.0.14: three columns on wide screens (product, original sources, resources), stacked on phones.
export function SiteFooter() {
  const { t } = useI18n();

  return (
    <footer className="border-t border-line bg-page">
      <div className="mx-auto grid max-w-6xl grid-cols-1 gap-10 px-4 py-12 sm:grid-cols-2 sm:px-8 md:grid-cols-3">
        <div className="sm:col-span-2 md:col-span-1">
          <div className="flex items-center gap-2.5">
            <BrandLogo className="h-7 w-7" />
            <span className="text-[17px] font-semibold tracking-tight text-ink">
              {site.name}
            </span>
          </div>
          <p className="mt-4 max-w-sm text-sm leading-6 text-ink-muted">{t.footer.blurb}</p>
        </div>
        <div className="text-sm">
          <p className="font-semibold text-ink">{t.footer.sources}</p>
          <ul className="mt-3 space-y-2 font-medium text-ink-secondary">
            <li>
              <ExternalLink href={site.sources.voiceOfGod}>{t.footer.sourceVoiceOfGod}</ExternalLink>
            </li>
            <li>
              <ExternalLink href={site.sources.website}>{t.footer.sourceKrefeld}</ExternalLink>
            </li>
            <li>
              <ExternalLink href={site.sources.broadcasts}>{t.footer.sourceBroadcasts}</ExternalLink>
            </li>
          </ul>
        </div>
        <div className="text-sm">
          <p className="font-semibold text-ink">{t.footer.resources}</p>
          <ul className="mt-3 space-y-2 font-medium text-ink-secondary">
            <li>
              <Link href="/download" className={linkClass}>
                {t.footer.download}
              </Link>
            </li>
            <li>
              <ExternalLink href={site.licenseHref}>{t.footer.license}</ExternalLink>
            </li>
            <li>
              <ExternalLink href={`https://github.com/${site.githubRepo}`}>{t.footer.github}</ExternalLink>
            </li>
            <li>
              <Link href="/feedback" className={linkClass}>
                {t.footer.contact}
              </Link>
            </li>
          </ul>
        </div>
      </div>
      <div className="border-t border-line">
        <div className="mx-auto max-w-6xl px-4 py-5 sm:px-8">
          <p className="text-sm leading-6 text-ink-muted">{t.footer.copyright}</p>
          <div className="mt-2 max-w-4xl space-y-1 text-xs leading-5 text-ink-muted">
            {t.footer.legal.map((line) => (
              <p key={line}>{line}</p>
            ))}
          </div>
        </div>
      </div>
    </footer>
  );
}
