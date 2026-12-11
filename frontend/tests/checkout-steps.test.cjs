/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs } = require('./load-ts.cjs');

const { tourCheckoutStep } = loadTs('src/lib/booking/rules.ts');
const tour = (extra = {}) => ({
  serviceType: 'tour', holdExpiresAt: '2026-11-23T10:10:00Z', status: 'pending', paidAt: null, canPay: true, ...extra,
});

test('a held tour order waiting for payment is on the payment step', () => {
  assert.equal(tourCheckoutStep(tour()), 3);
});

test('a paid or confirmed order has every step done, Hoàn tất included', () => {
  assert.equal(tourCheckoutStep(tour({ paidAt: '2026-11-23T10:05:00Z', canPay: false })), 5);
  assert.equal(tourCheckoutStep(tour({ status: 'confirmed', canPay: false })), 5, 'Hoàn tất shows ✓');
});

test('a held order that can no longer be paid stays before payment', () => {
  assert.equal(tourCheckoutStep(tour({ canPay: false })), 2);
});

test('cancelled orders and partner-confirmed hotel orders show no step bar', () => {
  assert.equal(tourCheckoutStep(tour({ status: 'cancelled', canPay: false })), null);
  assert.equal(tourCheckoutStep({ ...tour(), serviceType: 'hotel', holdExpiresAt: null }), null);
});

test('a held flight deal shows no tour step bar', () => {
  assert.equal(tourCheckoutStep(tour({ serviceType: 'flight' })), null);
});

test('the green line after booking stops asking to pay once the order is paid', () => {
  const { createdNoticeText } = loadTs('src/lib/booking/rules.ts');
  const order = extra => ({ ...tour(extra), code: 'SH1' });
  assert.equal(createdNoticeText(order()), 'Đã tạo đơn SH1 — thanh toán để xác nhận.');
  assert.equal(createdNoticeText(order({ status: 'confirmed', paidAt: '2026-11-23T10:05:00Z' })),
    'Đơn SH1 đã được thanh toán và xác nhận.');
});

test('the printed confirmation states whether the order is paid', () => {
  const { paymentStatusText } = loadTs('src/lib/booking/rules.ts');
  assert.equal(paymentStatusText({ paidAt: '2026-12-11T04:02:03Z', itemStatus: 'confirmed' }, '11/12/2026 11:02'),
    'Đã thanh toán lúc 11/12/2026 11:02');
  assert.equal(paymentStatusText({ paidAt: null, itemStatus: 'pending' }, null), 'Chưa thanh toán');
  assert.equal(paymentStatusText({ paidAt: null, itemStatus: 'cancelled' }, null), 'Đơn đã hủy, chưa thanh toán');
});
