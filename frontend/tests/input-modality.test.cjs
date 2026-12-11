/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const { loadTs } = require('./load-ts.cjs');

const { modalityOf } = loadTs('src/lib/ui/input-modality.ts');

test('Tab means keyboard navigation; a click or tap means pointer; typing changes nothing', () => {
  assert.equal(modalityOf({ type: 'keydown', key: 'Tab' }), 'keyboard');
  assert.equal(modalityOf({ type: 'pointerdown' }), 'pointer');
  assert.equal(modalityOf({ type: 'keydown', key: 'a' }), null, 'typing into a clicked field keeps the ring off');
  assert.equal(modalityOf({ type: 'keydown', key: 'Enter' }), null);
});

test('the search boxes draw their ring only for keyboard focus, in the theme-aware brand colour', () => {
  for (const [file, box] of [['header-contact.css', '.header-search'], ['listing.css', '.listing-search'],
    ['home.css', '.search-field']]) {
    const css = readFileSync(`src/styles/${file}`, 'utf8');
    const ring = `:root:not\\(\\[data-input="pointer"\\]\\) \\${box}:focus-within \\{[^}]*--focus-brand`;
    assert.match(css, new RegExp(ring));
    assert.doesNotMatch(css, new RegExp(`^\\${box}:focus-within`, 'm'), `${box} must not ring on mouse focus`);
  }
  const tokens = readFileSync('src/styles/tokens.css', 'utf8');
  assert.equal((tokens.match(/--focus-brand:/g) ?? []).length, 2, 'one value per theme');
});
