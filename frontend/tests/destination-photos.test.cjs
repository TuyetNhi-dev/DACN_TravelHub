/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for the seed generator. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs } = require('./load-ts.cjs');
const gen = require('../../scripts/seeds/destination-photos/generate.cjs');

const real = { ...loadTs('src/data/photo-library.ts'), ...loadTs('src/data/tour-place-photos.ts') };
const fake = (n, key) =>
  Array.from({ length: n }, (_, i) => ({ id: `${i + 1}-abc${key}`, page: `p${i}`, alt: `Ảnh ${i + 1} của 'sông'` }));
const library = Object.fromEntries(Object.keys(gen.SET_LABELS).map(key => [key, fake(3, key)]));
library.sapa = [
  { id: '9-sapa1', page: 'EXJPTXw48F4', alt: 'Ruộng bậc thang' },
  { id: '9-sapa2', page: '8tSX5I6__mU', alt: 'Đỉnh Fansipan' },
];

test('photos go by destination, are labelled with what they show, and skip tours that have photos', () => {
  const sql = gen.build(library);
  assert.match(sql,
    /l\.code IN \('city-can-tho', 'city-ben-tre', 'city-vinh-long', 'city-dong-thap', 'city-an-giang'\)/);
  assert.match(sql, /'Miền Tây sông nước: Ảnh 1 của ''sông'''/, 'quotes in alt text are escaped');
  assert.match(sql, /'Quảng Bình: Ảnh 1 của ''sông'''/);
  assert.match(sql, /NOT EXISTS \(SELECT 1 FROM tour_images existing WHERE existing\.tour_id = t\.id\);/);
});

test('the cover rotates with the tour id over the set size', () => {
  assert.match(gen.build(library), /\(MOD\(v\.idx \+ 3 - MOD\(t\.id, 3\), 3\) \+ 1\) \* 10/);
});

test('mislabelled photos are removed only where they still carry the wrong label', () => {
  const sql = gen.fixBlocks(library).join('\n');
  assert.match(sql, /DELETE FROM tour_images WHERE image_url LIKE '%photo-1531737212413-667205e1cda7\?%'\n/);
  assert.match(sql, /1531737212413-667205e1cda7\?%'\n  AND alt_text LIKE 'Sa Pa:%';/);
  assert.match(sql, /photo-1778809848221-effdbae7037d\?%'\n  AND alt_text LIKE 'Hà Nội:%';/);
});

test('SH-MB-017 gets the two true Sa Pa photos first, once', () => {
  const sql = gen.fixBlocks(library).join('\n');
  assert.match(sql, /ROW\(10, 'https:\/\/images\.unsplash\.com\/photo-9-sapa1\?[^']+', 'Sa Pa: Ruộng bậc thang'\)/);
  assert.match(sql, /WHERE t\.code = 'SH-MB-017'\n  AND NOT EXISTS .*\n    AND existing\.image_url = v\.image_url\);/);
});

test('a destination mapped to a set missing from the library stops the generator', () => {
  assert.throws(() => gen.build({}), /unknown photo set mekong/);
});

test('the per-place photos are credited like the gallery sets and never shadow one', () => {
  for (const [key, photos] of Object.entries(real.tourPlacePhotos)) {
    assert.ok(!(key in real.photoLibrary), `${key} also a gallery set`);
    assert.ok(gen.SET_LABELS[key], `${key} has no caption label`);
    for (const photo of photos) {
      assert.match(photo.id, /^\d+-[0-9a-f]+$/);
      assert.ok(photo.page && photo.author && photo.alt.length > 10);
    }
  }
});

test('the two once-misfiled photos now sit in the place they show', () => {
  const ids = key => real.photoLibrary[key].map(photo => photo.id);
  const hangMua = '1531737212413-667205e1cda7';
  const lanterns = '1778809848221-effdbae7037d';
  assert.ok(ids('ninhbinh').includes(hangMua) && !ids('sapa').includes(hangMua));
  assert.ok(ids('hoian').includes(lanterns) && !ids('hanoi').includes(lanterns));
});
