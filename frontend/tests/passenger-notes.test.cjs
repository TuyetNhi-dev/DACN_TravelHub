/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const { loadTs, plain } = require('./load-ts.cjs');

const rules = loadTs('src/lib/booking/rules.ts');
const contact = loadTs('src/data/site-contact.ts');
const policies = loadTs('src/data/policies.ts', { '@/data/site-contact': contact });

const adult = (note, fullName = 'Nguyễn An') => ({ fullName, passengerType: 'adult', birthDate: null, note });

test('notes are trimmed before sending and an empty note is sent as null', () => {
  const sent = plain(rules.trimPassengers([adult('  Ăn chay  ', ' Nguyễn An '), adult('   '), adult(undefined)]));
  assert.deepEqual(sent.map(p => [p.fullName, p.note]), [['Nguyễn An', 'Ăn chay'], ['Nguyễn An', null],
    ['Nguyễn An', null]]);
});

test('a note longer than 200 characters is caught before submitting, names first', () => {
  assert.equal(rules.MAX_PASSENGER_NOTE_LENGTH, 200);
  assert.equal(rules.passengersIssue([adult('a'.repeat(200))]), null);
  assert.match(rules.passengersIssue([adult('ok'), adult('a'.repeat(201))]), /khách thứ 2 tối đa 200 ký tự/);
  assert.match(rules.passengersIssue([adult('a'.repeat(201), 'A')]), /họ tên hợp lệ cho khách thứ 1/);
});

test('the note box is tour-only, optional, and says who sees it', () => {
  const fields = readFileSync('src/components/bookings/PassengerFields.tsx', 'utf8');
  assert.match(fields, /placeholder="Ví dụ: ăn chay, dị ứng hải sản…"/);
  assert.match(fields, /Tùy chọn\. Chỉ nhân viên phụ trách chuyến đi xem được/);
  assert.match(readFileSync('src/components/checkout/CheckoutInfoStep.tsx', 'utf8'), /withNote/);
  assert.doesNotMatch(readFileSync('src/components/flights/FlightBookingForm.tsx', 'utf8'), /withNote/);
});

test('both policies call the note sensitive, voluntary and deleted with the order', () => {
  const privacy = JSON.stringify(policies.privacyPolicy);
  const protection = JSON.stringify(policies.dataProtectionPolicy);
  for (const text of [privacy, protection]) {
    assert.match(text, /nhạy cảm/);
    assert.match(text, /xóa cùng/);
  }
  assert.match(protection, /tự nguyện/);
  assert.doesNotMatch(protection, /không chủ động thu thập dữ liệu cá nhân nhạy cảm/);
});
