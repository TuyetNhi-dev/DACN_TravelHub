/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs } = require('./load-ts.cjs');

const lib = loadTs('src/lib/tours/recommendations.ts');

const tour = { item: { id: '26' }, reasons: ['Cùng điểm đến Đà Nẵng'] };
const hotel = { item: { id: '1', city: 'TP. Hồ Chí Minh' }, reasons: [] };
const flight = { item: { offerId: '9', destinationCity: 'Hà Nội' }, reasons: [] };
const empty = { tours: [], hotels: [], flights: [] };

test('the section disappears only when every group is empty', () => {
  assert.equal(lib.hasAnyRecommendation(empty), false);
  assert.equal(lib.hasAnyRecommendation({ ...empty, tours: [tour] }), true);
  assert.equal(lib.hasAnyRecommendation({ ...empty, flights: [flight] }), true);
});

test('the "khách ở tỉnh khác" box needs a hotel or a flight, not just similar tours', () => {
  assert.equal(lib.hasTravelHelp({ ...empty, tours: [tour] }), false);
  assert.equal(lib.hasTravelHelp({ ...empty, hotels: [hotel] }), true);
  assert.equal(lib.TRAVEL_HELP_TITLE, 'Dành cho khách ở tỉnh khác');
});

test('group titles name the departure city, from the hotels or else the flights', () => {
  assert.equal(lib.meetingCity({ ...empty, hotels: [hotel], flights: [flight] }), 'TP. Hồ Chí Minh');
  assert.equal(lib.meetingCity({ ...empty, flights: [flight] }), 'Hà Nội');
  assert.equal(lib.meetingCity(empty), null);
  assert.equal(lib.flightGroupTitle('Hà Nội'), 'Vé máy bay tới Hà Nội');
  assert.equal(lib.hotelGroupTitle('Hà Nội'), 'Nghỉ tại Hà Nội đêm trước ngày đi');
  assert.equal(lib.hotelGroupTitle(null), 'Nghỉ đêm trước ngày đi');
});
