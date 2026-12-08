/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs } = require('./load-ts.cjs');

const vnpay = loadTs('src/lib/booking/vnpay-return.ts');

test('forwards only the vnp_ parameters so stray tags do not break the signature', () => {
  const query = vnpay.vnPayCallbackQuery({
    vnp_Amount: '199000000', vnp_OrderInfo: 'Thanh toan tour SH1', vnp_SecureHash: 'abc', utm_source: 'mail',
  });
  const params = new URLSearchParams(query);
  assert.equal(params.get('vnp_OrderInfo'), 'Thanh toan tour SH1');
  assert.equal(params.get('vnp_SecureHash'), 'abc');
  assert.equal(params.has('utm_source'), false);
});

test('a page opened without a VNPAY signature has nothing to verify', () => {
  assert.equal(vnpay.vnPayCallbackQuery({}), null);
  assert.equal(vnpay.vnPayCallbackQuery({ vnp_Amount: '100' }), null);
});

test('repeated parameters are dropped instead of guessing which one VNPAY signed', () => {
  const query = vnpay.vnPayCallbackQuery({ vnp_Amount: ['1', '2'], vnp_SecureHash: 'abc' });
  assert.equal(new URLSearchParams(query).has('vnp_Amount'), false);
});

test('each result links back to the order, or to the order list when it is unknown', () => {
  assert.equal(vnpay.vnPayResultHref('42'), '/don-hang/42');
  assert.equal(vnpay.vnPayResultHref(null), '/don-hang');
  assert.equal(vnpay.vnPayResultView('paid').tone, 'success');
  assert.equal(vnpay.vnPayResultView('failed').tone, 'error');
  assert.equal(vnpay.vnPayResultView('refund_needed').tone, 'warning');
  // Shared by a late payment and a duplicate one: the title must not claim the hold expired.
  assert.doesNotMatch(vnpay.vnPayResultView('refund_needed').title, /giữ chỗ/);
});
