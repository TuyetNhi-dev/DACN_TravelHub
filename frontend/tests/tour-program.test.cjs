/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs, plain } = require('./load-ts.cjs');

class ApiError extends Error {}
const decode = loadTs('src/lib/decode.ts', { '@/lib/api-client': { ApiError } });
const program = loadTs('src/lib/booking/tour-program.ts', { '@/lib/decode': decode });
const bookings = loadTs('src/services/bookings.ts', {
  '@/lib/booking/deposit-decode': loadTs('src/lib/booking/deposit-decode.ts', { '@/lib/decode': decode }),
  '@/lib/api-client': {}, '@/lib/decode': decode, '@/lib/booking/tour-program': program,
});

const raw = {
  itinerary: [{ dayNumber: 1, title: 'Hà Nội – Hạ Long', description: null }],
  included: ['Xe đưa đón'], excluded: ['Thuế VAT'], isCurrent: false,
};

test('the order program decodes the itinerary and both inclusion lists', () => {
  assert.deepEqual(plain(program.decodeTourProgram(raw)), raw);
  assert.equal(program.decodeTourProgram(undefined), null);
  assert.equal(program.decodeTourProgram(null), null);
});

test('an older order says the program shown is the current one', () => {
  assert.equal(program.programNote({ ...raw, isCurrent: false }), null);
  assert.match(program.programNote({ ...raw, isCurrent: true }), /Chương trình hiện hành/);
});

test('order detail carries the program', () => {
  const detail = bookings.decodeBookingDetail({
    id: '7', code: 'SH1', serviceType: 'tour', status: 'confirmed', itemStatus: 'confirmed', title: 'Hạ Long',
    subtitle: null, startDate: '2027-01-10', total: 1, createdAt: '2026-12-01T00:00:00Z', holdExpiresAt: null,
    customer: null, endDate: null, subtotal: 1, discountTotal: 0, supplierConfirmationCode: null, terms: null,
    priceLines: [], passengers: [], paidAt: null, canCancel: false, canPay: false, canPaySimulated: false,
    canPaySePay: false,
    cancellationQuote: null, nonRefundable: false, program: raw,
  });
  assert.equal(detail.program.itinerary[0].title, 'Hà Nội – Hạ Long');
});
