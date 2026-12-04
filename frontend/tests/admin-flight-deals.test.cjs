/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs, plain } = require('./load-ts.cjs');

const deals = loadTs('src/lib/admin/flight-deals.ts');
const decode = loadTs('src/lib/decode.ts', { '@/lib/api-client': { ApiError: Error } });
const flightDecode = loadTs('src/lib/admin/flight-decode.ts', { '@/lib/decode': decode });

const offer = (allotmentSeats, soldSeats) => ({
  id: '7', airline: 'Demo Air', flightNumber: 'DEMO101', originCode: 'SGN', originName: 'TP. Hồ Chí Minh',
  destinationCode: 'HAN', destinationName: 'Hà Nội', departAt: '2026-12-08T05:40:00Z',
  arriveAt: '2026-12-08T07:50:00Z', cabinClass: 'economy', quotedPrice: 1290000, allotmentSeats, soldSeats,
  isFeatured: false, status: 'active', canEdit: true,
});

test('an allotment may shrink down to the seats sold or held, never below (same rule as the server)', () => {
  assert.equal(deals.allotmentProblem(offer(30, 28), '28'), null);
  assert.equal(deals.allotmentProblem(offer(30, 28), '60'), null);
  assert.match(deals.allotmentProblem(offer(30, 28), '27'), /28 ghế/);
  assert.match(deals.allotmentProblem(offer(30, 0), '0'), /1 đến 500/);
  assert.match(deals.allotmentProblem(offer(30, 0), '501'), /1 đến 500/);
  assert.match(deals.allotmentProblem(offer(30, 0), '2.5'), /1 đến 500/);
});

test('emptying the field removes a deal only while no seat is sold or held', () => {
  assert.equal(deals.allotmentProblem(offer(30, 0), ''), null);
  assert.match(deals.allotmentProblem(offer(30, 2), ' '), /không gỡ deal/);
  assert.equal(deals.toAllotment(''), null);
  assert.equal(deals.toAllotment('12'), 12);
});

test('an unchanged allotment sends nothing; a plain quote with an empty field is unchanged, not an error', () => {
  assert.equal(deals.allotmentUnchanged(offer(30, 0), '30'), true);
  assert.equal(deals.allotmentUnchanged(offer(null, 0), ''), true);
  assert.equal(deals.allotmentProblem(offer(null, 0), ''), null);
  assert.equal(deals.allotmentUnchanged(offer(null, 0), '10'), false);
});

test('seat summary never promises seats on a plain quote', () => {
  assert.equal(deals.seatSummary(offer(null, 0)), 'Báo giá, chờ xác nhận');
  assert.equal(deals.seatSummary(offer(30, 28)), '28/30 ghế đã bán hoặc đang giữ');
});

test('a saved row replaces only itself and keeps the page total', () => {
  const page = { items: [offer(30, 1), { ...offer(10, 0), id: '8' }], total: 42 };
  const next = plain(deals.withOffer(page, { ...offer(40, 1), isFeatured: true }));
  assert.deepEqual(next.items.map(o => [o.id, o.allotmentSeats, o.isFeatured]), [['7', 40, true], ['8', 10, false]]);
  assert.equal(next.total, 42);
});

test('decoder refuses unknown cabin or status codes', () => {
  assert.equal(flightDecode.decodeFlightOffer(offer(30, 2)).allotmentSeats, 30);
  assert.throws(() => flightDecode.decodeFlightOffer({ ...offer(30, 2), cabinClass: 'vip' }));
  assert.throws(() => flightDecode.decodeFlightOffer({ ...offer(30, 2), status: 'sold_out' }));
});
