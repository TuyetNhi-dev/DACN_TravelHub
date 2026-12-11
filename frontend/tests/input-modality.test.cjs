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

test('the inputs inside the search boxes lose their own ring where the global input ring is declared', () => {
  // The global ring is nested in body:not(...), so only an exception in the same block can outrank it.
  const refresh = readFileSync('src/styles/refresh.css', 'utf8');
  const global = refresh.indexOf('input:focus-visible, select:focus-visible, textarea:focus-visible');
  const exception = refresh.indexOf(
    ':is(.header-search, .listing-search, .search-field) :is(input, select):focus-visible { outline: none; }');
  assert.ok(global > 0 && exception > global, 'exception right after the global input ring');
  const blockEnd = refresh.indexOf('\n}', global);
  assert.ok(exception < blockEnd, 'inside the same body:not(...) block');
});

test('every other customer search field drops the ring only after a click, never for Tab', () => {
  const refresh = readFileSync('src/styles/refresh.css', 'utf8');
  const afterClick = ':root[data-input="pointer"] & '
    + ':is([role="search"] :is(input, select), input[type="search"]):focus-visible';
  assert.ok(refresh.includes(afterClick));
  for (const file of ['hotels/HotelListPage.tsx', 'flights/FlightSearchForm.tsx', 'flights/FlightSandboxSearch.tsx']) {
    assert.match(readFileSync(`src/components/${file}`, 'utf8'), /<form [^>]*role="search"/, file);
  }
});

test('boxes that ring their whole field do so only for keyboard focus', () => {
  for (const [file, box] of [['content.css', '.help-search-box'], ['budget-planner.css', '.budget-amount-box']]) {
    const css = readFileSync(`src/styles/${file}`, 'utf8');
    assert.ok(css.includes(`:root:not([data-input="pointer"]) ${box}:focus-within { outline:`), file);
    assert.ok(!css.includes(`\n${box}:focus-within { outline`), `${file}: no ring on a click`);
  }
});

