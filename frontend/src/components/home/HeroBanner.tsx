"use client";

import { useRef, useState, type CSSProperties } from "react";
import Image from "next/image";
import Link from "next/link";
import { Icon } from "@/components/ui/Icon";
import { heroSlides, type HeroSlide } from "@/data/home";
import { useHeroParallax } from "@/hooks/useHeroParallax";
import { useHeroSlides, type SlideTransition } from "@/hooks/useHeroSlides";
import { heroClassName, splitGraphemes } from "@/lib/home/hero-motion";
import { getDestinationImages } from "@/lib/media";
import { HeroDeck } from "./HeroDeck";
import { HeroPager } from "./HeroPager";

const SLIDE_DURATION_MS = 7000;
const TOTAL = heroSlides.length;

export function HeroBanner() {
  const { index, previous, transition, changed, moving, go } = useHeroSlides(TOTAL);
  // Keyboard focus pauses the slideshow so focused content does not change under the user.
  const [focused, setFocused] = useState(false);
  const [stopped, setStopped] = useState(false);
  const root = useRef<HTMLDivElement>(null);
  useHeroParallax(root);
  const slide = heroSlides[index];
  const classes = [heroClassName({ stopped, focused, changed }), moving ? "is-moving" : "",
    transition === "vt" ? "is-vt" : ""].filter(Boolean).join(" ");

  return (
    <div
      ref={root}
      className={classes}
      style={{ "--slide-duration": `${SLIDE_DURATION_MS}ms` } as CSSProperties}
      onFocus={event => setFocused(event.target.matches(":focus-visible"))}
      onBlur={() => setFocused(false)}
    >
      <HeroBackdrop index={index} previous={previous} transition={transition} />
      <span key={`ghost-${slide.place}`} className="hero-ghost" aria-hidden="true">{slide.place}</span>
      <HeroRoute />

      <div className="container hero-stage">
        <div className="hero-copy-col">
          <HeroCopy slide={slide} />
          <HeroPager index={index} paused={stopped}
            onPrev={() => go(current => current - 1)}
            onNext={() => go(current => current + 1)}
            onTogglePause={() => setStopped(!stopped)} />
        </div>
        <div className="hero-side">
          <HeroGlass />
          <HeroDeck index={index} onSelect={target => go(() => target)} />
        </div>
      </div>
    </div>
  );
}

/** Decorative flight path with a plane flying along it. */
function HeroRoute() {
  return (
    <svg className="hero-route" viewBox="0 0 1200 200" preserveAspectRatio="none" aria-hidden="true">
      <path d="M-20 170 C 300 20, 760 10, 1220 90" />
      <g className="hero-route-plane"><path d="M-12 -6 L14 0 L-12 6 L-6 0 Z" /></g>
    </svg>
  );
}

function HeroGlass() {
  return (
    <div className="hero-glass">
      <span className="deal-icon"><Icon name="ticket" /></span>
      <span><b>Giữ chỗ tour khi thanh toán</b><small>Khách sạn, vé máy bay: giá hợp đồng, chờ xác nhận</small></span>
    </div>
  );
}

/** The CSS fallback marks the entering and leaving images; a view transition animates its own snapshots. */
function backdropClass(i: number, index: number, previous: number | null, transition: SlideTransition): string {
  const css = transition === "css";
  if (i === index) return css ? "is-active is-entering" : "is-active";
  return css && i === previous ? "is-leaving" : "";
}

function HeroBackdrop({ index, previous, transition }:
  { index: number; previous: number | null; transition: SlideTransition }) {
  return (
    <div className="hero-backdrop">
      {heroSlides.map((item, i) => (
        // Decorative: the headline already names the destination.
        <Image key={item.place} src={getDestinationImages(item.place)[0].src} alt="" fill sizes="100vw"
          loading={i === 0 ? "eager" : "lazy"}
          fetchPriority={i === 0 ? "high" : "auto"} className={backdropClass(i, index, previous, transition)} />
      ))}
      <span className="hero-shade" />
    </div>
  );
}

function HeroCopy({ slide }: { slide: HeroSlide }) {
  const letters = splitGraphemes(slide.place);
  // --n: letter count, so the region line, text and buttons enter after the last letter.
  return (
    <div className="hero-copy-panel" key={slide.place} style={{ "--n": letters.length } as CSSProperties}>
      <span className="hero-eyebrow">
        <span className="hero-eyebrow-line" />
        {slide.region} · Việt Nam
      </span>
      <h1 aria-label={`Khám phá ${slide.place}`}>
        <span className="hero-lead">Khám phá</span>
        <span className="hero-title" aria-hidden="true">
          {letters.map((char, i) => (
            <span key={i} style={{ "--i": i } as CSSProperties}>{char === " " ? " " : char}</span>
          ))}
        </span>
      </h1>
      <p className="hero-desc">{slide.tagline}</p>
      <div className="hero-actions">
        <Link className="btn btn-primary btn-large hero-shine" href={`/tour?q=${encodeURIComponent(slide.query)}`}>
          Xem tour {slide.place} <Icon name="arrow" />
        </Link>
        <Link className="btn btn-large hero-ghost-btn" href={`/khach-san?q=${encodeURIComponent(slide.query)}`}>
          <Icon name="hotel" size={18} /> Khách sạn
        </Link>
      </div>
    </div>
  );
}
