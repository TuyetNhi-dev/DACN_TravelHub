/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs } = require('./load-ts.cjs');

const nearby = loadTs('src/lib/tours/nearby-departures.ts', {
  '@/lib/tours/sellable': loadTs('src/lib/tours/sellable.ts'),
});
const TODAY = '2026-12-13';
const dep = (id, date, seats, extra = {}) => ({
  id, departureDate: date, returnDate: date, departureFrom: 'Hà Nội', capacity: 20, availableSeats: seats,
  adultPrice: 3_000_000, childPrice: null, infantPrice: null, isNonRefundable: false, status: 'open',
  isBookable: seats > 0, departurePoint: null, ...extra,
});
const ids = list => list.map(d => d.id).join(',');

test('offers departures of the same tour that fit the whole party, nearest date first', () => {
  const chosen = dep('c', '2026-12-20', 1);
  const list = [chosen, dep('a', '2026-12-27', 5), dep('b', '2026-12-18', 4), dep('d', '2026-12-22', 2),
    dep('e', '2026-12-23', 9)];
  // 2 days before and 2 after tie: the earlier date first; 'd' has only 2 seats, still enough for 2.
  assert.equal(ids(nearby.nearbyDepartures(list, chosen, 2, TODAY)), 'b,d,e');
  assert.equal(ids(nearby.nearbyDepartures(list, chosen, 3, TODAY)), 'b,e,a', 'too few seats are skipped');
});

test('leaves out past, closed, full and far-away departures, and finds nothing when none fit', () => {
  const chosen = dep('c', '2026-12-20', 0);
  const list = [chosen, dep('past', '2026-12-12', 9), dep('today', TODAY, 9),
    dep('closed', '2026-12-21', 9, { status: 'closed', isBookable: false }), dep('full', '2026-12-19', 0),
    dep('far', '2027-02-01', 9)];
  assert.equal(ids(nearby.nearbyDepartures(list, chosen, 1, TODAY)), '');
  assert.equal(nearby.nearbyDepartures([chosen], chosen, 1, TODAY).length, 0);
});

test('never offers more than three', () => {
  const chosen = dep('c', '2026-12-20', 0);
  const list = [chosen, ...['21', '22', '23', '24', '25'].map(d => dep(d, `2026-12-${d}`, 9))];
  assert.equal(nearby.nearbyDepartures(list, chosen, 1, TODAY).length, 3);
});

test('says why the chosen departure cannot take the party, using the server figures', () => {
  assert.equal(nearby.shortageText(dep('a', '2026-12-20', 0), 2), 'Lịch này đã hết chỗ.');
  assert.equal(nearby.shortageText(dep('a', '2026-12-20', 1), 2), 'Lịch này không đủ chỗ cho 2 khách (còn 1 chỗ).');
  assert.equal(nearby.shortageText(dep('a', '2026-12-20', 5, { status: 'closed', isBookable: false }), 2),
    'Lịch này đã ngừng nhận khách.');
  assert.equal(nearby.shortageText(dep('a', '2026-12-20', 5), 5), null);
  assert.equal(nearby.seatsNeeded({ adultCount: 2, childCount: 1, infantCount: 1 }), 3, 'infants take no seat');
});
