/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs, plain } = require('./load-ts.cjs');

const rules = loadTs('src/lib/booking/rules.ts');
const phone = loadTs('src/lib/phone-vn.ts');
const lib = loadTs('src/lib/booking/contact.ts', { '@/lib/booking/rules': rules, '@/lib/phone-vn': phone });

const other = changes => ({ ...lib.EMPTY_CONTACT, forOther: true, fullName: 'Trần Thị Bình', phone: '0903 123 456',
  email: '', ...changes });

test('booking for yourself sends no contact and needs no extra fields', () => {
  assert.equal(lib.contactIssue(lib.EMPTY_CONTACT), null);
  assert.equal(lib.contactRequest({ ...lib.EMPTY_CONTACT, fullName: 'left over' }), null);
});

test('đặt hộ needs a name and a Vietnamese phone; email is optional but must look like one', () => {
  assert.equal(lib.contactIssue(other()), null);
  assert.match(lib.contactIssue(other({ fullName: 'B' })), /Người liên hệ: Họ tên/);
  assert.match(lib.contactIssue(other({ phone: '12345' })), /định dạng Việt Nam/);
  assert.match(lib.contactIssue(other({ email: 'not-an-email' })), /Email người liên hệ/);
  assert.equal(lib.contactIssue(other({ email: 'binh@example.com' })), null);
});

test('the request trims fields and sends an empty email as null', () => {
  assert.deepEqual(plain(lib.contactRequest(other({ fullName: '  Bình ', email: '  ' }))),
    { fullName: 'Bình', phone: '0903 123 456', email: null });
});
