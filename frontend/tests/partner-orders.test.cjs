/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs, plain } = require('./load-ts.cjs');

const format = loadTs('src/lib/format.ts');
const actions = loadTs('src/lib/admin/booking-actions.ts');
class ApiError extends Error {}
const decode = loadTs('src/lib/decode.ts', { '@/lib/api-client': { ApiError } });
const bookings = loadTs('src/services/bookings.ts', {
  '@/lib/booking/deposit-decode': loadTs('src/lib/booking/deposit-decode.ts', { '@/lib/decode': decode }),
  '@/lib/api-client': {}, '@/lib/decode': decode,
  '@/lib/booking/tour-program': loadTs('src/lib/booking/tour-program.ts', { '@/lib/decode': decode }),
});
const rules = loadTs('src/lib/booking/partner-payment.ts', { '@/lib/format': format });

test('staff cancel and reject send their reason; confirm sends the partner code', () => {
  assert.deepEqual(plain(actions.adminActionBody('reject', '  Hết phòng ngày 20/12 ')),
    { reason: 'Hết phòng ngày 20/12' });
  assert.deepEqual(plain(actions.adminActionBody('cancel', 'Khách gọi hủy')), { reason: 'Khách gọi hủy' });
  assert.deepEqual(plain(actions.adminActionBody('confirm', ' HTL-1 ')), { supplierConfirmationCode: 'HTL-1' });
  assert.deepEqual(plain(actions.adminActionBody('confirm', '  ')), { supplierConfirmationCode: null });
  assert.deepEqual(plain(actions.adminActionBody('complete', '')), {});
  assert.equal(actions.needsReason('reject'), true);
  assert.equal(actions.needsReason('cancel'), true);
  assert.equal(actions.needsReason('complete'), false);
});

const detail = extra => ({
  id: '7', code: 'SH1', serviceType: 'hotel', status: 'pending', itemStatus: 'awaiting_payment', title: 'KS',
  subtitle: null, startDate: '2026-12-20', total: 1, createdAt: '2026-12-01T00:00:00Z', holdExpiresAt: null,
  customer: null, endDate: null, subtotal: 1, discountTotal: 0, supplierConfirmationCode: 'HTL', terms: null,
  priceLines: [], passengers: [], paidAt: null, canCancel: true, canPay: true, canPaySimulated: true,
  canPaySePay: false,
  cancellationQuote: null, nonRefundable: false, ...extra,
});

test('a confirmed partner order carries its payment deadline, shown in Vietnam time', () => {
  const booking = bookings.decodeBookingDetail(detail({ paymentDueAt: '2026-12-02T03:00:00Z' }));
  assert.equal(booking.paymentDueAt, '2026-12-02T03:00:00Z');
  assert.equal(rules.paymentDueText(booking), 'Đối tác đã xác nhận. Vui lòng thanh toán trước 10:00 02/12/2026.');
  assert.equal(bookings.decodeBookingDetail(detail({})).paymentDueAt, null);
  assert.equal(rules.paymentDueText({ ...booking, canPay: false }), null);
});
