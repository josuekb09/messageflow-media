"use client";

import Link from "next/link";
import { BrandLogo } from "@/components/brand-logo";
import { DownloadButton } from "@/components/download-button";
import { LanguageSwitcher } from "@/components/language-switcher";
import { useI18n } from "@/components/language-provider";
import { site } from "@/lib/site";

export function SiteHeader() {
  const { t } = useI18n();
  const links = [
    { href: "/#video", label: t.nav.video },
    { href: "/#tour", label: t.nav.tour },
    { href: "/#library", label: t.nav.library },
    { href: "/#install", label: t.nav.install },
  ];

  return (
    <header className="sticky top-0 z-40 border-b border-line bg-page/95 pt-[env(safe-area-inset-top)] backdrop-blur supports-[backdrop-filter]:bg-page/85">
      <div className="mx-auto flex h-16 max-w-6xl items-center justify-between gap-4 px-4 sm:px-8">
        <Link href="/" className="flex min-w-0 shrink items-center gap-2.5" aria-label={site.name}>
          <BrandLogo className="h-8 w-8 shrink-0" />
          <span className="hidden truncate text-[17px] font-semibold tracking-[-0.015em] text-ink min-[400px]:inline">
            {site.name}
          </span>
        </Link>
        <nav aria-label={site.name} className="hidden lg:block">
          <ul className="flex items-center gap-1">
            {links.map((link) => (
              <li key={link.href}>
                <a
                  href={link.href}
                  className="rounded-md px-3 py-2 text-[14px] font-medium text-ink-secondary transition-colors hover:text-ink"
                >
                  {link.label}
                </a>
              </li>
            ))}
          </ul>
        </nav>
        <div className="flex shrink-0 items-center gap-2 sm:gap-3">
          <LanguageSwitcher />
          <div className="hidden sm:block">
            <DownloadButton />
          </div>
        </div>
      </div>
    </header>
  );
}
