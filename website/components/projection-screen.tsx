"use client";

import { Pause, Play, Search } from "lucide-react";
import { useEffect, useState, useSyncExternalStore } from "react";
import { useI18n } from "@/components/language-provider";

/**
 * A drawn copy of the MessageFlow projection window. The words are exactly what the
 * app projects (King James Version, and The Christian Hymnal no. 25), in the same order
 * of lines; nothing here is invented or shortened.
 */
const slides = [
  {
    kind: "bible" as const,
    heading: "1 Thessalonians 4:16",
    lines: [
      "For the Lord himself shall descend from heaven with a shout, with the voice of the archangel, and with the trump of God: and the dead in Christ shall rise first:",
    ],
  },
  {
    kind: "song" as const,
    heading: "25. I SURRENDER ALL",
    lines: ["I surrender all,", "I surrender all,", "All to Thee, my blessed Saviour,", "I surrender all."],
  },
];

const SLIDE_MS = 7000;

const MOTION_QUERY = "(prefers-reduced-motion: reduce)";
function subscribeMotion(onChange: () => void) {
  const media = window.matchMedia(MOTION_QUERY);
  media.addEventListener("change", onChange);
  return () => media.removeEventListener("change", onChange);
}
function prefersReducedMotion() {
  return window.matchMedia(MOTION_QUERY).matches;
}

export function ProjectionScreen() {
  const { t } = useI18n();
  const [index, setIndex] = useState(0);
  const [paused, setPaused] = useState(false);
  const [typing, setTyping] = useState({ slide: 0, chars: 0 });
  const reduced = useSyncExternalStore(subscribeMotion, prefersReducedMotion, () => false);

  const query = slides[index].kind === "bible" ? t.screen.bibleQuery : t.screen.songQuery;

  // Types the operator's search once per slide, then keeps it.
  useEffect(() => {
    if (reduced) return;
    let n = 0;
    const timer = window.setInterval(() => {
      n += 1;
      setTyping({ slide: index, chars: n });
      if (n >= query.length) window.clearInterval(timer);
    }, 45);
    return () => window.clearInterval(timer);
  }, [index, query, reduced]);
  const typed = reduced ? query.length : typing.slide === index ? typing.chars : 0;

  useEffect(() => {
    if (paused || reduced) return;
    const timer = window.setTimeout(() => setIndex((i) => (i + 1) % slides.length), SLIDE_MS);
    return () => window.clearTimeout(timer);
  }, [index, paused, reduced]);

  return (
    <figure className="w-full" translate="no">
      <div
        role="group"
        aria-roledescription="carousel"
        aria-label={t.screen.label}
        className="relative overflow-hidden rounded-[14px] border border-[#1c2738] bg-black shadow-[var(--shadow-lift)]"
      >
        <div className="relative aspect-video">
          {slides.map((slide, i) => (
            <div
              key={slide.heading}
              aria-hidden={i !== index}
              className={`screen-slide absolute inset-0 flex flex-col items-center px-[6%] pb-[7%] pt-[4.5%] text-center text-white ${
                i === index ? "opacity-100" : "opacity-0"
              }`}
            >
              <p className="screen-text text-[clamp(10px,1.5vw,15px)] text-white/90">{slide.heading}</p>
              <div className="flex flex-1 items-center">
                <p
                  className={`screen-text text-balance ${
                    slide.kind === "bible"
                      ? "text-[clamp(15px,2.35vw,25px)] leading-[1.35]"
                      : "text-[clamp(16px,2.4vw,30px)] leading-[1.3] whitespace-nowrap"
                  }`}
                >
                  {slide.lines.map((line, n) => (
                    <span key={n} className="block">
                      {line}
                    </span>
                  ))}
                </p>
              </div>
            </div>
          ))}
        </div>
      </div>
      <div className="mt-3 flex items-center gap-2">
        <div className="flex h-11 min-w-0 flex-1 items-center gap-2.5 rounded-[10px] border border-line bg-card px-3.5 text-[14px] text-ink shadow-[var(--shadow)]">
          <Search aria-hidden="true" className="h-4 w-4 shrink-0 text-ink-muted" />
          <span className="truncate" aria-hidden="true">
            {query.slice(0, typed)}
            <span className="caret" />
          </span>
          <span className="sr-only">{query}</span>
        </div>
        <button
          type="button"
          onClick={() => setPaused((p) => !p)}
          aria-label={paused ? t.screen.play : t.screen.pause}
          className="inline-flex h-11 w-11 shrink-0 items-center justify-center rounded-[10px] border border-line bg-card text-ink-secondary transition-colors hover:text-ink"
        >
          {paused ? <Play aria-hidden="true" className="h-4 w-4" /> : <Pause aria-hidden="true" className="h-4 w-4" />}
        </button>
      </div>
      <figcaption className="mt-3 text-[13px] text-ink-muted">{t.screen.caption}</figcaption>
    </figure>
  );
}
