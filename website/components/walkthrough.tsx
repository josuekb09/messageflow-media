"use client";

import Image from "next/image";
import { useI18n } from "@/components/language-provider";
import { screens, walkthroughOrder } from "@/lib/media";

export function Walkthrough() {
  const { t } = useI18n();
  const w = t.walkthrough;

  return (
    <section id="tour" className="scroll-mt-16 bg-page">
      <div className="mx-auto max-w-6xl px-4 py-16 sm:px-8 sm:py-24">
        <div className="max-w-2xl">
          <h2 className="text-balance text-[2rem] leading-[1.1] text-ink sm:text-[2.6rem]">{w.title}</h2>
          <p className="mt-4 text-[16px] leading-7 text-ink-secondary sm:text-[17px]">{w.lead}</p>
        </div>
        <ol className="mt-14 space-y-16 sm:space-y-24">
          {walkthroughOrder.map((key, index) => {
            const item = w.items[key];
            const shot = screens[key];
            const flip = index % 2 === 1;
            return (
              <li key={key} className="grid items-center gap-8 lg:grid-cols-12 lg:gap-12">
                <div className={`lg:col-span-4 ${flip ? "lg:order-2" : ""}`}>
                  <p className="text-[14px] font-semibold tabular-nums text-accent-text">
                    {index + 1}/{walkthroughOrder.length}
                  </p>
                  <h3 className="mt-2 text-balance text-[1.5rem] leading-[1.2] text-ink sm:text-[1.75rem]">{item.title}</h3>
                  <p className="mt-4 text-pretty text-[16px] leading-7 text-ink-secondary">{item.body}</p>
                </div>
                <div className={`lg:col-span-8 ${flip ? "lg:order-1" : ""}`}>
                  <div className="device">
                    <div className="device-screen">
                      <Image
                        src={shot.src}
                        alt={item.alt}
                        width={shot.width}
                        height={shot.height}
                        sizes="(min-width: 1152px) 720px, (min-width: 1024px) 64vw, 100vw"
                        quality={85}
                        className="block h-auto w-full"
                      />
                    </div>
                  </div>
                </div>
              </li>
            );
          })}
        </ol>
      </div>
    </section>
  );
}
