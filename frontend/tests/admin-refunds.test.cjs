/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs } = require('./load-ts.cjs');

const refunds = loadTs('src/lib/admin/refunds.ts');

test('"Đã hoàn" needs the VNPAY refund code, "Hoàn thất bại" the reason', () => {
  assert.equal(refunds.refundIssue('succeeded', ' VNP-889 '), null);
  assert.match(refunds.refundIssue('succeeded', '   '), /mã giao dịch hoàn/);
  assert.match(refunds.refundIssue('succeeded', 'A'.repeat(refunds.MAX_REFUND_CODE_LENGTH + 1)), /tối đa 160/);
  assert.equal(refunds.refundIssue('failed', 'Thẻ đã đóng'), null);
  assert.match(refunds.refundIssue('failed', ''), /lý do/);
});

test('every refund status has a label; an unknown one is shown as is', () => {
  assert.equal(refunds.refundStatusMeta('pending').label, 'Cần hoàn qua VNPAY');
  assert.equal(refunds.refundStatusMeta('failed').tone, 'danger');
  assert.equal(refunds.refundStatusMeta('weird').label, 'weird');
});
