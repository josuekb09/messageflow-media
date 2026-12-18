import type { Metadata, Viewport } from "next";
import { cookies } from "next/headers";
import localFont from "next/font/local";
import { LanguageProvider } from "@/components/language-provider";
import { RevealObserver } from "@/components/reveal-observer";
import { SiteFooter } from "@/components/site-footer";
import { SiteHeader } from "@/components/site-header";
import {
  LOCALE_COOKIE,
  defaultLocale,
  isLocale,
  localeHtmlLang,
} from "@/lib/i18n";
import { site } from "@/lib/site";
import "./globals.css";

// Fonts are served by the site itself (no call to Google Fonts). Each subset is its own
// family so the browser takes the accented letters from the latin-ext file.
const uiLatin = localFont({ src: "./fonts/instrument-sans-latin-wght-normal.woff2", weight: "400 700", variable: "--font-ui-latin", display: "swap" });
const uiExt = localFont({ src: "./fonts/instrument-sans-latin-ext-wght-normal.woff2", weight: "400 700", variable: "--font-ui-ext", display: "swap" });
const screenLatin = localFont({ src: "./fonts/source-sans-3-latin-wght-normal.woff2", weight: "200 900", variable: "--font-screen-latin", display: "swap" });
const screenExt = localFont({ src: "./fonts/source-sans-3-latin-ext-wght-normal.woff2", weight: "200 900", variable: "--font-screen-ext", display: "swap" });
const fontVars = [uiLatin, uiExt, screenLatin, screenExt].map((font) => font.variable).join(" ");

export const metadata: Metadata = {
  metadataBase: new URL(site.url),
  title: {
    default: `${site.name} — ${site.tagline}`,
    template: `%s · ${site.name}`,
  },
  description: site.description,
  applicationName: site.name,
  alternates: {
    canonical: "/",
  },
  openGraph: {
    type: "website",
    locale: "en_US",
    url: site.url,
    siteName: site.name,
    title: `${site.name} — ${site.tagline}`,
    description: site.description,
  },
  twitter: {
    card: "summary_large_image",
    title: `${site.name} — ${site.tagline}`,
    description: site.description,
  },
};

export const viewport: Viewport = {
  themeColor: "#ffffff",
  colorScheme: "light",
  width: "device-width",
  initialScale: 1,
  viewportFit: "cover",
};

export default async function RootLayout({ children }: LayoutProps<"/">) {
  const cookieStore = await cookies();
  const stored = cookieStore.get(LOCALE_COOKIE)?.value;
  const initialLocale = isLocale(stored) ? stored : defaultLocale;

  return (
    <html
      lang={localeHtmlLang[initialLocale]}
      className={`${fontVars} h-full overflow-x-clip antialiased`}
      style={{ ["--font-ui" as string]: "var(--font-ui-latin), var(--font-ui-ext)", ["--font-projection" as string]: "var(--font-screen-latin), var(--font-screen-ext)" }}
      data-scroll-behavior="smooth"
      suppressHydrationWarning
    >
      <head>
        {/* Marks that JavaScript runs before the first paint, so scroll-reveal content
            is hidden only when it will also be shown again. */}
        <script dangerouslySetInnerHTML={{ __html: "document.documentElement.classList.add('js')" }} />
      </head>
      <body className="flex min-h-full flex-col overflow-x-clip bg-page font-sans text-ink">
        <LanguageProvider initialLocale={initialLocale}>
          <SiteHeader />
          <div className="flex-1">{children}</div>
          <SiteFooter />
          <RevealObserver />
        </LanguageProvider>
      </body>
    </html>
  );
}
