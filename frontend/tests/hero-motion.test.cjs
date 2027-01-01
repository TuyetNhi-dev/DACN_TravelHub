/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const { loadTs, plain } = require('./load-ts.cjs');

const motion = loadTs('src/lib/home/hero-motion.ts');
// Same module in a context without Intl.Segmenter: the combining-mark fallback.
const fallback = loadTs('src/lib/home/hero-motion.ts', {}, { Intl: {} });

const desktop = { reducedMotion: false, finePointer: true, width: 1280, viewTransitions: true };

test('Vietnamese names split into whole letters, precomposed or decomposed', () => {
  for (const split of [motion.splitGraphemes, fallback.splitGraphemes]) {
    assert.deepEqual(plain(split('Đà Nẵng')), ['Đ', 'à', ' ', 'N', 'ẵ', 'n', 'g']);
    const decomposed = plain(split('Đà Nẵng'.normalize('NFD')));
    assert.equal(decomposed.length, 7);
    assert.equal(decomposed[4].normalize('NFC'), 'ẵ');
    assert.equal(decomposed.join(''), 'Đà Nẵng'.normalize('NFD'));
    assert.deepEqual(plain(split('Phú Quốc')), ['P', 'h', 'ú', ' ', 'Q', 'u', 'ố', 'c']);
  }
});

test('reduced motion turns every effect off; phones keep the entrance without depth', () => {
  assert.deepEqual(plain(motion.motionPlan({ ...desktop, reducedMotion: true })),
    { animated: false, parallax: false, viewTransition: false });
  assert.deepEqual(plain(motion.motionPlan(desktop)), { animated: true, parallax: true, viewTransition: true });
  assert.equal(motion.motionPlan({ ...desktop, width: 767 }).parallax, false);
  assert.equal(motion.motionPlan({ ...desktop, finePointer: false }).parallax, false);
  assert.equal(motion.motionPlan({ ...desktop, viewTransitions: false }).viewTransition, false);
});

test('reduced motion in CSS: no entrance, shrink or view-transition motion, a quick cross-fade only', () => {
  const css = readFileSync('src/styles/hero-motion.css', 'utf8');
  const reduced = css.slice(css.indexOf('@media (prefers-reduced-motion: reduce)'));
  assert.match(reduced, /\.hero-immersive, \.hero-stage \{ animation: none !important; \}/);
  assert.match(reduced, /transition: opacity \.3s ease !important/);
  assert.match(reduced, /::view-transition-new\(hero-bg\)\s*\{ animation: none; \}/);
  const base = readFileSync('src/styles/hero.css', 'utf8');
  const baseReduced = base.slice(base.indexOf('@media (prefers-reduced-motion: reduce)'));
  assert.match(baseReduced, /\.hero-immersive \*, \.hero-immersive \*::after \{ animation: none !important/);
});

test('pause (button or keyboard focus) stops the progress line and every loop', () => {
  const paused = motion.heroClassName({ stopped: true, focused: false, changed: true });
  assert.equal(paused, 'hero-immersive is-paused is-animated');
  assert.match(motion.heroClassName({ stopped: false, focused: true, changed: false }), /is-paused/);
  assert.equal(motion.heroClassName({ stopped: false, focused: false, changed: false }), 'hero-immersive');
  assert.match(readFileSync('src/styles/hero.css', 'utf8'),
    /\.hero-immersive\.is-paused \.hero-pager-fill \{ animation-play-state: paused; \}/);
  const loops = readFileSync('src/styles/hero-motion.css', 'utf8');
  for (const part of ['.hero-ghost', '.hero-glass', '.hero-route > path', '.hero-route-plane']) {
    assert.match(loops, new RegExp(`is-paused :is\\([^)]*${part.replace(/[.>]/g, '\\$&')}`));
  }
  assert.match(loops, /is-paused \.hero-shine::after \{ animation-play-state: paused; \}/);
});

test('the first slide has no entrance motion: it only starts after a change', () => {
  const css = readFileSync('src/styles/hero-motion.css', 'utf8');
  assert.match(css, /\.hero-immersive\.is-animated \.hero-title span \{/);
  assert.doesNotMatch(readFileSync('src/styles/hero.css', 'utf8'), /\.hero-title span \{[^}]*animation/);
});

test('pointer offset is -1..1 from the centre and smoothing settles exactly', () => {
  const box = { left: 100, top: 50, width: 200, height: 100 };
  assert.deepEqual(plain(motion.pointerOffset(200, 100, box)), { x: 0, y: 0 });
  assert.deepEqual(plain(motion.pointerOffset(300, 150, box)), { x: 1, y: 1 });
  assert.deepEqual(plain(motion.pointerOffset(-50, 0, box)), { x: -1, y: -1 });
  let value = 1;
  for (let frame = 0; frame < 200 && value !== 0; frame++) value = motion.smoothToward(value, 0);
  assert.equal(value, 0);
});
