/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs } = require('./load-ts.cjs');

const sepay = loadTs('src/lib/booking/sepay-return.ts');

test('the return URL names the order and how the customer left SePay', () => {
  const back = sepay.sePayReturn({ provider: 'sepay', booking: '42' });
  assert.equal(back.bookingId, '42');
  assert.equal(back.kind, 'returned');
  assert.equal(sepay.sePayReturn({ booking: '42', status: 'failed' }).kind, 'failed');
  assert.equal(sepay.sePayReturn({ booking: '42', status: 'cancelled' }).kind, 'cancelled');
  assert.equal(sepay.sePayReturn({ booking: '42', status: 'paid' }).kind, 'returned', 'no status means paid');
});

test('a page without a well-formed order id has nothing to check', () => {
  assert.equal(sepay.sePayReturn({ provider: 'sepay' }), null);
  assert.equal(sepay.sePayReturn({ booking: '../admin' }), null);
  assert.equal(sepay.sePayReturn({ booking: ['1', '2'] }), null);
});

test('the order status from the server decides the message, not the return URL', () => {
  assert.equal(sepay.sePayResultView('confirmed', 'failed').tone, 'success');
  assert.equal(sepay.sePayResultView('cancelled', 'returned').title, 'Đơn đã hủy');
  assert.equal(sepay.sePayResultView('pending', 'cancelled').tone, 'error');
  const waiting = sepay.sePayResultView('pending', 'returned');
  assert.equal(waiting.canRecheck, true);
  assert.equal(waiting.tone, 'warning');
});
