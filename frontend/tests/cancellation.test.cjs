/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs, plain } = require('./load-ts.cjs');

const format = { formatCurrency: v => `${v.toLocaleString('vi-VN')} ₫` };
const lib = loadTs('src/lib/booking/cancellation.ts', { '@/lib/format': format });

// "Mẫu A", as GET /api/policies/cancellation returns it.
const TIERS = [
  { minDaysBefore: 15, feePercent: 10 }, { minDaysBefore: 8, feePercent: 30 }, { minDaysBefore: 4, feePercent: 50 },
  { minDaysBefore: 1, feePercent: 75 }, { minDaysBefore: 0, feePercent: 100 },
];

test('fee table rows read from the furthest departure, whatever order the server sends', () => {
  const rows = plain(lib.cancellationTierRows([...TIERS].reverse()));
  assert.deepEqual(rows.map(row => row.when), [
    'Từ 15 ngày trở lên trước ngày đi', '8–14 ngày trước ngày đi', '4–7 ngày trước ngày đi',
    '1–3 ngày trước ngày đi', 'Trong ngày khởi hành',
  ]);
  assert.equal(rows[0].fee, '10% giá trị đơn');
  assert.equal(rows[4].fee, '100% (không hoàn tiền)');
});

test('cancel dialog states the fee and the refund, or that nothing is refunded', () => {
  const quote = {
    daysBeforeDeparture: 10, feePercent: 30, fee: 3_000_000, refundAmount: 7_000_000, nonRefundable: false,
  };
  assert.match(lib.cancellationQuoteText(quote), /phí 30%.*Số tiền hoàn lại: 7\.000\.000 ₫/);
  assert.match(lib.cancellationQuoteText({ ...quote, nonRefundable: true }), /giá ưu đãi.*không được hoàn tiền/);
  assert.match(lib.cancellationQuoteText({ ...quote, feePercent: 100, fee: 10_000_000, refundAmount: 0 }),
    /không được hoàn tiền/);
});
