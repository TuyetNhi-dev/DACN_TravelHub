/* eslint-disable @typescript-eslint/no-require-imports -- reads the component and CSS as text. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');

const component = readFileSync('src/components/assistant/BackToTop.tsx', 'utf8');
const launcher = readFileSync('src/components/assistant/AssistantLauncher.tsx', 'utf8');
const css = readFileSync('src/styles/assistant.css', 'utf8');

test('"Lên đầu trang" is named for screen readers and appears only after scrolling', () => {
  assert.match(component, /aria-label="Lên đầu trang"/);
  assert.match(component, /window\.scrollY > window\.innerHeight/);
  assert.match(component, /if \(!visible\) return null/);
});

test('it lives in the floating dock, so it stacks above the contact buttons instead of over them', () => {
  const dock = /<div className=\{open \? "contact-dock is-chatting" : "contact-dock"\}>\s*\{!open && <BackToTop \/>\}/;
  assert.match(launcher, dock);
  assert.match(css, /\.contact-dock:has\(\.contact-toggle\.is-open\) \.back-to-top \{ display: none; \}/);
});

test('nothing floating is printed', () => {
  assert.match(css, /@media print \{ \.contact-dock, \.assistant-panel \{ display: none !important; \} \}/);
});
