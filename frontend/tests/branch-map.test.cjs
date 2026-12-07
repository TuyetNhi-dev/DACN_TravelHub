/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs, plain } = require('./load-ts.cjs');

const lib = loadTs('src/lib/branch-map.ts');

const NAME_FIELD = ['case', ['has', 'name:nonlatin'],
  ['concat', ['get', 'name:latin'], ' ', ['get', 'name:nonlatin']], ['coalesce', ['get', 'name_en'], ['get', 'name']]];
const style = () => ({
  version: 8,
  sources: { openmaptiles: { type: 'vector', url: 'https://tiles.openfreemap.org/planet' } },
  layers: [
    { id: 'water', type: 'fill', source: 'openmaptiles', 'source-layer': 'water', paint: { 'fill-color': '#a0c8f0' } },
    { id: 'label_state', type: 'symbol', source: 'openmaptiles', 'source-layer': 'place',
      filter: ['==', ['get', 'class'], 'state'],
      layout: { 'text-field': NAME_FIELD, 'text-font': ['Noto Sans Italic'] }, paint: { 'text-color': '#633' } },
    { id: 'water_name', type: 'symbol', source: 'openmaptiles', 'source-layer': 'water_name',
      layout: { 'text-field': NAME_FIELD, 'text-font': ['Noto Sans Italic'] }, paint: { 'text-color': '#495e91' } },
    { id: 'road_shield', type: 'symbol', source: 'openmaptiles', 'source-layer': 'transportation_name',
      layout: { 'text-field': ['to-string', ['get', 'ref']] } },
  ],
});
const tileJson = { tiles: ['https://tiles.openfreemap.org/planet/x/{z}/{x}/{y}.pbf'], minzoom: 0, maxzoom: 14 };
const prepared = () => plain(lib.prepareStyle(style(), tileJson));
const layer = (result, id) => result.layers.find(item => item.id === id);
const OUTSIDE_EAST_SEA = ['!', ['within', plain(lib.EAST_SEA_AREA)]];

/** Ray casting on the polygon's outer ring. */
function inside([x, y], ring) {
  let hit = false;
  for (let i = 0, j = ring.length - 1; i < ring.length; j = i++) {
    const [xi, yi] = ring[i];
    const [xj, yj] = ring[j];
    if ((yi > y) !== (yj > y) && x < ((xj - xi) * (y - yi)) / (yj - yi) + xi) hit = !hit;
  }
  return hit;
}

test('name labels read name:vi, else the default name; road numbers stay as they are', () => {
  const result = prepared();
  const localName = ['coalesce', ['get', 'name:vi'], ['get', 'name']];
  assert.deepEqual(layer(result, 'label_state').layout['text-field'], localName);
  assert.deepEqual(layer(result, 'water_name').layout['text-field'], localName);
  assert.deepEqual(layer(result, 'road_shield').layout['text-field'], ['to-string', ['get', 'ref']]);
  assert.equal(lib.usesName(['get', 'ref']), false);
  assert.equal(lib.usesName(NAME_FIELD), true);
});

test('no tile label is drawn inside the East Sea; other layers are untouched', () => {
  const result = prepared();
  assert.deepEqual(layer(result, 'label_state').filter, ['all', OUTSIDE_EAST_SEA, ['==', ['get', 'class'], 'state']]);
  assert.deepEqual(layer(result, 'water_name').filter, OUTSIDE_EAST_SEA);
  assert.deepEqual(layer(result, 'water'), style().layers[0]);
});

test('SàiHành draws the archipelagos as Vietnamese, styled like the map\'s own labels', () => {
  const result = prepared();
  const names = result.sources['vn-sea-labels'].data.features.map(feature => feature.properties.name);
  assert.deepEqual(names, ['Quần đảo Hoàng Sa (Việt Nam)', 'Quần đảo Trường Sa (Việt Nam)', 'Biển Đông']);
  const archipelago = layer(result, 'vn-sea-labels-archipelago');
  assert.deepEqual(archipelago.paint, { 'text-color': '#633' });
  assert.deepEqual(layer(result, 'vn-sea-labels-sea').paint, { 'text-color': '#495e91' });
  assert.deepEqual(archipelago.filter, ['==', ['get', 'kind'], 'archipelago']);
  assert.equal(result.layers.at(-1).id, 'vn-sea-labels-sea', 'drawn last, above the map');
});

test('the tile source carries OpenFreeMap, OpenMapTiles and OpenStreetMap contributors', () => {
  const source = prepared().sources.openmaptiles;
  assert.deepEqual(source.tiles, tileJson.tiles);
  assert.equal(source.maxzoom, 14);
  for (const credit of ['OpenFreeMap', '© OpenMapTiles', '© OpenStreetMap contributors'])
    assert.ok(source.attribution.includes(credit), credit);
  assert.equal(source.url, undefined);
});

test('the East Sea area covers both archipelagos but not the Vietnamese coast, Hainan or Palawan', () => {
  const ring = plain(lib.EAST_SEA_AREA).coordinates[0];
  for (const label of plain(lib.VIETNAMESE_SEA_LABELS)) assert.ok(inside(label.coordinates, ring), label.name);
  const outside = { 'Lý Sơn': [109.12, 15.38], 'Phú Quý': [108.93, 10.52], 'Đà Nẵng': [108.2, 16.05],
    'Nha Trang': [109.19, 12.24], 'Hải Khẩu': [110.33, 20.03], 'Puerto Princesa': [118.74, 9.74] };
  for (const [name, point] of Object.entries(outside)) assert.equal(inside(point, ring), false, name);
});

test('the opening view holds both archipelagos and fits inside the panning limit', () => {
  const [[west, south], [east, north]] = plain(lib.VIETNAM_BOUNDS);
  const [[minX, minY], [maxX, maxY]] = plain(lib.MAX_BOUNDS);
  for (const { coordinates: [x, y] } of plain(lib.VIETNAMESE_SEA_LABELS))
    assert.ok(x >= west && x <= east && y >= south && y <= north);
  assert.ok(west >= minX && south >= minY && east <= maxX && north <= maxY);
});
