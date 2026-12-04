/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs, plain } = require('./load-ts.cjs');

const invoice = loadTs('src/lib/booking/invoice.ts');
const filled = {
  wanted: true, companyName: ' Công ty A ', taxCode: '0312345678', address: ' HCM ', email: ' KeToan@A.vn ',
};

test('no invoice unless ticked; ticked details are trimmed and the email lower-cased', () => {
  assert.equal(invoice.toInvoiceInput({ ...filled, wanted: false }), null);
  assert.equal(invoice.invoiceIssue({ ...filled, wanted: false, taxCode: 'x' }), null);
  assert.deepEqual(plain(invoice.toInvoiceInput(filled)), {
    companyName: 'Công ty A', taxCode: '0312345678', address: 'HCM', email: 'ketoan@a.vn',
  });
});

test('tax codes follow the server pattern: 10 digits, or 10 digits plus -XXX', () => {
  assert.equal(invoice.invoiceIssue(filled), null);
  assert.equal(invoice.invoiceIssue({ ...filled, taxCode: '0312345678-001' }), null);
  for (const bad of ['031234567', '0312345678-01', 'MST0312345'])
    assert.match(invoice.invoiceIssue({ ...filled, taxCode: bad }), /Mã số thuế/);
  assert.match(invoice.invoiceIssue({ ...filled, companyName: ' ' }), /tên đơn vị/);
  assert.match(invoice.invoiceIssue({ ...filled, email: 'no-at-sign' }), /Email/);
});

test('an order\'s invoice fills the form ticked; none leaves it empty', () => {
  const form = invoice.invoiceFormFrom({ companyName: 'A', taxCode: '0312345678', address: 'HCM', email: 'a@b.vn',
    invoiceNumber: null, issuedAt: null });
  assert.equal(form.wanted, true);
  assert.equal(invoice.invoiceFormFrom(null).wanted, false);
});
