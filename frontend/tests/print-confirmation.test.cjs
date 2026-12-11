/* eslint-disable @typescript-eslint/no-require-imports -- reads the components as text. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');

const print = readFileSync('src/components/bookings/PrintConfirmation.tsx', 'utf8');
const page = readFileSync('src/components/bookings/CustomerBookingPage.tsx', 'utf8');

test('the printed confirmation names the customer who booked', () => {
  assert.match(page, /<PrintCustomer account=\{account\} \/>/);
  for (const label of ['Họ tên', 'Email', 'Điện thoại']) assert.match(print, new RegExp(`<dt>${label}</dt>`));
});

test('the logo loads eagerly, since its block is hidden until printing', () => {
  assert.match(print, /className="print-logo" loading="eager"/);
});
