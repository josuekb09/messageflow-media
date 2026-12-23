import type { Metadata } from "next";
import { DownloadCenter, DownloadHero } from "@/components/download-center";
import { HowItWorks } from "@/components/how-it-works";
import { site } from "@/lib/site";

export const metadata: Metadata = {
  title: "Download",
  description: `Download MessageFlow Media ${site.version} for Windows. Free for churches, works offline: sermons, Bibles, and songs in English, French, and Kiswahili, and Brother Frank's documents in English and French.`,
  alternates: {
    canonical: "/download",
  },
  openGraph: {
    url: "/download",
  },
};

export default function DownloadPage() {
  return (
    <main>
      <DownloadHero />
      <DownloadCenter />
      <HowItWorks />
    </main>
  );
}
