/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs, plain } = require('./load-ts.cjs');

class ApiError extends Error {}
const decode = loadTs('src/lib/decode.ts', { '@/lib/api-client': { ApiError } });
const format = loadTs('src/lib/format.ts');
const deposit = loadTs('src/lib/booking/deposit.ts', { '@/lib/format': format }, { Intl, Date });
const depositDecode = loadTs('src/lib/booking/deposit-decode.ts', { '@/lib/decode': decode });

const payment = extra => ({ plan: 'deposit', depositAmount: 5000000, amountPaid: 5000000, balanceDue: 5000000,
  balanceDueAt: '2027-01-13T17:00:00Z', orderValue: null, ...extra });

test('the payment of an order decodes, and an older API without it reads as paid in full', () => {
  assert.deepEqual(plain(depositDecode.decodePayment(payment())), payment());
  assert.equal(depositDecode.decodePayment(undefined), null);
  assert.throws(() => depositDecode.decodePayment(payment({ plan: 'later' })));
  assert.deepEqual(plain(depositDecode.decodePaymentRecord({ id: '1', provider: 'vnpay', purpose: 'balance',
    amount: 5000000, status: 'succeeded', paidAt: '2027-01-02T03:00:00Z', createdAt: '2027-01-02T03:00:00Z' })),
  { id: '1', provider: 'vnpay', purpose: 'balance', amount: 5000000, status: 'succeeded',
    paidAt: '2027-01-02T03:00:00Z', createdAt: '2027-01-02T03:00:00Z' });
});

test('the deposit offer of a quote decodes, with the reason when it is not offered', () => {
  const offer = { amount: 5000000, balance: 5000000, balanceDueDate: '2027-01-13' };
  assert.deepEqual(plain(depositDecode.decodeOffer(offer)),
    { amount: 5000000, balance: 5000000, balanceDueDate: '2027-01-13' });
  assert.equal(depositDecode.decodeOffer(null), null);
});

test('the balance deadline reads as the last Vietnam day it can be paid', () => {
  // 17:00 UTC on the 13th is 00:00 on the 14th in Vietnam: payable until the end of the 13th.
  assert.equal(deposit.balanceDueLabel('2027-01-13T17:00:00Z'), 'hết ngày 13/01/2027');
  assert.equal(deposit.balanceDueLabel(null), '');
  assert.equal(deposit.dueDayLabel('2027-01-13'), 'hết ngày 13/01/2027');
});

test('payment choices: pay in full always, the deposit only when the server offers it', () => {
  const offer = { amount: 5000000, balance: 5000000, balanceDueDate: '2027-01-13' };
  assert.deepEqual(plain(deposit.paymentChoices(10000000, offer)).map(c => [c.value, c.amount]),
    [['full', 10000000], ['deposit', 5000000]]);
  assert.deepEqual(plain(deposit.paymentChoices(10000000, null)).map(c => c.value), ['full']);
  assert.match(deposit.DEPOSIT_RULE, /tự hủy theo chính sách hủy/);
});

test('an order owes when a balance is left; the admin column reads collected / owed', () => {
  assert.equal(deposit.isOwing(payment()), true);
  assert.equal(deposit.isOwing(payment({ balanceDue: 0 })), false);
  assert.equal(deposit.isOwing(null), false);
  assert.equal(deposit.collectedOwedText(payment()).replace(/\s/g, ' '), 'Đã thu 5.000.000 ₫ · Còn nợ 5.000.000 ₫');
  assert.equal(deposit.collectedOwedText(payment({ balanceDue: 0, amountPaid: 10000000 })).replace(/\s/g, ' '),
    'Đã thu 10.000.000 ₫');
  assert.equal(deposit.PURPOSE_LABELS.balance, 'Phần còn lại');
  assert.deepEqual([...deposit.BALANCE_FILTERS.map(f => f.value)], ['due_soon', 'overdue']);
});

test('an order still owing has no e-ticket yet', () => {
  const checkIn = loadTs('src/lib/admin/check-in.ts', { '@/lib/format': format });
  const tour = extra => ({ serviceType: 'tour', itemStatus: 'confirmed', ...extra });
  assert.equal(checkIn.hasTicket(tour({ payment: payment() })), false);
  assert.equal(checkIn.hasTicket(tour({ payment: payment({ balanceDue: 0 }) })), true);
  assert.equal(checkIn.hasTicket(tour({})), true);
});
