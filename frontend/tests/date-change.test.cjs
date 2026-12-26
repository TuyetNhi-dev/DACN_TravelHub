/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs, plain } = require('./load-ts.cjs');

class ApiError extends Error {}
const decode = loadTs('src/lib/decode.ts', { '@/lib/api-client': { ApiError } });
const lib = loadTs('src/lib/admin/date-change.ts', { '@/lib/decode': decode });

const booking = extra => ({ serviceType: 'tour', itemStatus: 'confirmed', startDate: '2027-01-20', ...extra });
const manager = { manageCatalog: true };

test('the button shows on paid tours before departure, for managers', () => {
  assert.equal(lib.canChangeDate(booking(), '2026-12-26', manager), true);
  assert.equal(lib.canChangeDate(booking(), '2026-12-26', { manageCatalog: false }), false);
  assert.equal(lib.canChangeDate(booking({ serviceType: 'hotel' }), '2026-12-26', manager), false);
  assert.equal(lib.canChangeDate(booking({ itemStatus: 'pending' }), '2026-12-26', manager), false);
  assert.equal(lib.canChangeDate(booking({ startDate: '2026-12-26' }), '2026-12-26', manager), false);
});

test('under seven days before departure the button is locked with the reason', () => {
  assert.equal(lib.dateChangeLock(booking({ startDate: '2027-01-02' }), '2026-12-26'), null);
  assert.match(lib.dateChangeLock(booking({ startDate: '2027-01-01' }), '2026-12-26'), /dưới 7 ngày/);
});

test('options decode with their refusal so dearer departures can be greyed out', () => {
  const row = {
    departureId: '9', departureDate: '2027-02-01', returnDate: '2027-02-03', departureFrom: 'Hà Nội', seatsLeft: 5,
    newPrice: 8000000, feePercent: 10, fee: 800000, refund: 0, allowed: false,
    refusal: 'Lịch này giá cao hơn: vui lòng hủy và đặt lại.',
  };
  assert.deepEqual(plain(lib.decodeDateChangeOption(row)), row);
  assert.equal(lib.decodeDateChangeOption({ ...row, allowed: true, refusal: null }).refusal, null);
});
