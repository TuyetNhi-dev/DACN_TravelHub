/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs, plain } = require('./load-ts.cjs');

const format = { formatCurrency: v => `${v} ₫`, formatDate: v => v, normalizeSearch: v => v };
const rules = loadTs('src/lib/booking/rules.ts');
const cart = loadTs('src/lib/cart/rules.ts', { '@/lib/format': format });
const display = loadTs('src/lib/tours/display.ts', {
  '@/lib/tours/sellable': loadTs('src/lib/tours/sellable.ts'),
  '@/lib/format': format, '@/lib/calendar/vn-holidays': {}, '@/lib/calendar/lunar': {},
});

const infant = birthDate => ({ fullName: 'Bé Na', passengerType: 'infant', birthDate });
const adult = { fullName: 'Nguyễn An', passengerType: 'adult', birthDate: null };
const departure = infantPrice => ({ adultPrice: 4_000_000, childPrice: 3_000_000, infantPrice });

test('infants need a birth date and must be under 2 on the departure day, as the API checks', () => {
  const issue = born => rules.infantBirthIssue([adult, infant(born)], '2026-12-20', '2026-11-30');
  assert.equal(issue('2025-06-01'), null);
  assert.equal(issue('2024-12-21'), null);
  assert.match(issue('2024-12-20'), /Khách thứ 2/); // turns 2 on the departure day
  assert.match(issue('2026-12-01'), /dưới 2 tuổi/); // not born yet
  assert.match(issue(null), /cần ngày sinh/);
});

test('changing counts keeps typed names and adds infants last', () => {
  const resized = rules.resizePassengers([{ ...adult }, infant('2025-06-01')], 2, 0, 1);
  assert.deepEqual(plain(resized.map(p => p.passengerType)), ['adult', 'adult', 'infant']);
  assert.equal(resized[2].birthDate, '2025-06-01');
});

test('infants are priced only where the departure sells them, and never above one per adult', () => {
  const counts = { adultCount: 1, childCount: 0, infantCount: 2 };
  // Kept even where the departure takes no infants: the panel blocks booking and says why.
  assert.deepEqual(plain(display.bookableCounts(counts)), { ...counts, infantCount: 1 });
  assert.deepEqual(plain(display.bookableCounts({ ...counts, adultCount: 1, infantCount: 3 })),
    { ...counts, adultCount: 1, infantCount: 1 });
  assert.equal(display.tourEstimate(departure(500_000), 1, 1, 1), 7_500_000);
});

test('guest cart lines saved before infants existed still load, as no infants', () => {
  const old = { departureId: '100', adultCount: 2, childCount: 0, adultPriceSeen: 1, childPriceSeen: null,
    updatedAt: '2026-11-21T03:00:00Z' };
  const [line] = cart.parseGuestCart(JSON.stringify([old, { ...old, departureId: '200', infantCount: 3 }]));
  assert.equal(line.infantCount, 0);
  assert.equal(line.infantPriceSeen, null);
  assert.equal(cart.parseGuestCart(JSON.stringify([{ ...old, infantCount: 3 }])).length, 0);
});

test('cart warnings and labels mention infants', () => {
  const item = { adultCount: 2, childCount: 0, infantCount: 1, status: 'unavailable', infantPrice: null };
  assert.match(cart.cartWarning(item), /em bé/);
  assert.equal(cart.travelersLabel({ adultCount: 2, childCount: 1, infantCount: 1 }), '2 người lớn, 1 trẻ em, 1 em bé');
});
