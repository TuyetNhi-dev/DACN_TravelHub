/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs, plain } = require('./load-ts.cjs');

const route = loadTs('src/lib/tours/route-map.ts');
const daNang = { name: 'Đà Nẵng', latitude: 16.068501, longitude: 108.224024 };
const hoiAn = { name: 'Hội An', latitude: 15.88804, longitude: 108.336788 };

test('departure then destination, numbered in travel order', () => {
  const stops = plain(route.routeStops(daNang, hoiAn));
  assert.deepEqual(stops.map(s => [s.number, s.name, s.role]),
    [[1, 'Đà Nẵng', 'departure'], [2, 'Hội An', 'destination']]);
  assert.equal(route.stopLabel(stops[0]), '1. Đà Nẵng (nơi khởi hành)');
  assert.equal(route.routeSummary(stops), 'Lộ trình: khởi hành từ Đà Nẵng, đến Hội An.');
});

test('one pin when the tour starts at its destination or the departure has no coordinates', () => {
  assert.deepEqual(plain(route.routeStops({ ...hoiAn, name: 'Hội An (phố cổ)' }, hoiAn)).map(s => s.name), ['Hội An']);
  assert.deepEqual(plain(route.routeStops(null, hoiAn)).map(s => [s.number, s.role]), [[1, 'destination']]);
  assert.equal(route.routeSummary(route.routeStops(null, hoiAn)), 'Điểm đến: Hội An.');
});

test('no destination coordinates: no stops, so the page hides the map', () => {
  assert.equal(route.routeStops(daNang, null).length, 0);
  assert.equal(route.routeSummary([]), '');
});

test('the dashed line runs through the stops as [longitude, latitude]', () => {
  const line = plain(route.routeLine(route.routeStops(daNang, hoiAn)));
  assert.equal(line.geometry.type, 'LineString');
  assert.deepEqual(line.geometry.coordinates, [[108.224024, 16.068501], [108.336788, 15.88804]]);
});
