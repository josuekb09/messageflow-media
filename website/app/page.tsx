import { CtaBand } from "@/components/cta-band";
import { FeatureMatrix } from "@/components/feature-matrix";
import { Hero } from "@/components/hero";
import { HowItWorks } from "@/components/how-it-works";
import { SolveSection } from "@/components/solve-section";
import { VideoSection } from "@/components/video-section";
import { Walkthrough } from "@/components/walkthrough";

export default function HomePage() {
  return (
    <main>
      <Hero />
      <SolveSection />
      <VideoSection />
      <Walkthrough />
      <FeatureMatrix />
      <HowItWorks />
      <CtaBand />
    </main>
  );
}
