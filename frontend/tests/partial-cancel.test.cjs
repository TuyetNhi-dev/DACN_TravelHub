/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs, plain } = require('./load-ts.cjs');

const lib = loadTs('src/lib/admin/partial-cancel.ts');
class ApiError extends Error {}
const decode = loadTs('src/lib/decode.ts', { '@/lib/api-client': { ApiError } });
const bookings = loadTs('src/services/bookings.ts', {
  '@/lib/booking/deposit-decode': loadTs('src/lib/booking/deposit-decode.ts', { '@/lib/decode': decode }),
  '@/lib/api-client': {}, '@/lib/decode': decode,
  '@/lib/booking/tour-program': loadTs('src/lib/booking/tour-program.ts', { '@/lib/decode': decode }),
});

const booking = extra => ({
  serviceType: 'tour', itemStatus: 'confirmed', startDate: '2027-01-10',
  passengers: [
    { id: '1', fullName: 'A', passengerType: 'adult' }, { id: '2', fullName: 'B', passengerType: 'adult' },
    { id: '3', fullName: 'C', passengerType: 'child' },
  ], ...extra,
});
const manager = { manageCatalog: true };

test('only a paid tour with more than one traveller, before departure, for a manager', () => {
  assert.equal(lib.canPartialCancel(booking(), '2026-12-26', manager), true);
  assert.equal(lib.canPartialCancel(booking(), '2026-12-26', { manageCatalog: false }), false);
  assert.equal(lib.canPartialCancel(booking({ serviceType: 'hotel' }), '2026-12-26', manager), false);
  assert.equal(lib.canPartialCancel(booking({ itemStatus: 'pending' }), '2026-12-26', manager), false);
  assert.equal(lib.canPartialCancel(booking({ startDate: '2026-12-26' }), '2026-12-26', manager), false);
  assert.equal(lib.canPartialCancel(booking({ passengers: [{ id: '1', passengerType: 'adult' }] }), '2026-12-26',
    manager), false);
});

test('the screen refuses a choice the server would refuse', () => {
  const party = booking().passengers;
  assert.match(lib.selectionProblem(party, []), /Chọn khách/);
  assert.match(lib.selectionProblem(party, ['1', '2', '3']), /Hủy đơn đã thanh toán/);
  assert.match(lib.selectionProblem(party, ['1', '2']), /người lớn/);
  assert.equal(lib.selectionProblem(party, ['3']), null);
});

test('order detail decodes traveller ids and the change history', () => {
  const detail = bookings.decodeBookingDetail({
    id: '7', code: 'SH1', serviceType: 'tour', status: 'confirmed', itemStatus: 'confirmed', title: 'Hạ Long',
    subtitle: null, startDate: '2027-01-10', total: 1, createdAt: '2026-12-01T00:00:00Z', holdExpiresAt: null,
    customer: null, endDate: null, subtotal: 1, discountTotal: 0, supplierConfirmationCode: null, terms: null,
    priceLines: [], paidAt: null, canCancel: false, canPay: false, canPaySimulated: false, canPaySePay: false,
    cancellationQuote: null, nonRefundable: false,
    passengers: [{ id: '5', fullName: 'A', passengerType: 'adult', birthDate: null, note: null }],
    changes: [{ at: '2026-12-26T01:00:00Z', type: 'partial_cancel', summary: 'Hủy 1 khách', amountDelta: -900000 }],
  });
  assert.equal(detail.passengers[0].id, '5');
  assert.deepEqual(plain(detail.changes), [
    { at: '2026-12-26T01:00:00Z', type: 'partial_cancel', summary: 'Hủy 1 khách', amountDelta: -900000 },
  ]);
});
