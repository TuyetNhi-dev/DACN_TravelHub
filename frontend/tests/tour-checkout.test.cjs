/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs, plain } = require('./load-ts.cjs');

const format = loadTs('src/lib/format.ts');
const bookingRules = loadTs('src/lib/booking/rules.ts');
const phone = loadTs('src/lib/phone-vn.ts');
const checkout = loadTs('src/lib/booking/checkout.ts', {
  '@/lib/booking/contact': loadTs('src/lib/booking/contact.ts',
    { '@/lib/booking/rules': bookingRules, '@/lib/phone-vn': phone }),
  '@/lib/booking/invoice': loadTs('src/lib/booking/invoice.ts'),
  '@/lib/cart/rules': loadTs('src/lib/cart/rules.ts', { '@/lib/format': format }),
  '@/lib/phone-vn': phone,
  '@/lib/route-params': loadTs('src/lib/route-params.ts'),
});

const choice = { tourId: '92', departureId: '240', adultCount: 2, childCount: 1, infantCount: 1 };
const account = { fullName: 'Khách Demo', email: 'Demo@saihanh.example', phone: '0901234567' };
const asParams = href => Object.fromEntries(new URL(href, 'https://x').searchParams);

test('the checkout URL carries the choice and the step, and reads back the same', () => {
  const info = checkout.checkoutHref(choice);
  const review = checkout.checkoutHref(choice, 'xac-nhan');
  assert.match(info, /^\/dat-tour\?tour=92&departure=240&adults=2&children=1&infants=1$/);
  assert.equal(new URL(review, 'https://x').searchParams.get('buoc'), 'xac-nhan');
  assert.deepEqual(plain(checkout.parseCheckout(asParams(info))), { step: 'thong-tin', choice });
  assert.equal(checkout.parseCheckout(asParams(review)).step, 'xac-nhan');
});

test('a URL without a valid tour, departure or adult count opens no checkout', () => {
  assert.equal(checkout.parseCheckout({ departure: '240', adults: '2' }).choice, null);
  assert.equal(checkout.parseCheckout({ tour: '92', departure: '1 OR 1=1', adults: '2' }).choice, null);
  assert.equal(checkout.parseCheckout({ tour: '92', departure: '240', adults: '0' }).choice, null);
  assert.equal(checkout.parseCheckout({ tour: '92', departure: '240', adults: '1', buoc: 'x' }).step, 'thong-tin');
});

test('the account\'s own details send no contact; an edited phone, no phone or đặt hộ sends one', () => {
  const own = checkout.contactFromAccount(account);
  assert.equal(checkout.orderContact({ ...own, email: 'demo@saihanh.example', phone: '090 123 4567' }, account),
    null, 'same person, number typed with spaces, email case ignored');
  assert.deepEqual(plain(checkout.orderContact({ ...own, phone: '0912345678' }, account)),
    { fullName: 'Khách Demo', phone: '0912345678', email: 'Demo@saihanh.example' });
  const google = { ...account, phone: null };
  assert.equal(checkout.contactFromAccount(google).phone, '');
  assert.notEqual(checkout.orderContact({ ...checkout.contactFromAccount(google), phone: '0912345678' }, google), null);
  const other = { forOther: true, fullName: 'Bà Ngoại', phone: '0912345678', email: '' };
  assert.deepEqual(plain(checkout.orderContact(other, account)),
    { fullName: 'Bà Ngoại', phone: '0912345678', email: null });
});

test('the contact always needs a name and a phone, even without đặt hộ', () => {
  assert.match(checkout.checkoutContactIssue({ ...checkout.contactFromAccount({ ...account, phone: null }) }),
    /Người liên hệ/);
  assert.equal(checkout.checkoutContactIssue(checkout.contactFromAccount(account)), null);
});

test('a stored draft is used only when it has the expected shape', () => {
  const draft = checkout.emptyDraft(account);
  assert.deepEqual(plain(checkout.parseDraft(JSON.stringify(draft))), plain(draft));
  assert.equal(checkout.parseDraft(null), null);
  assert.equal(checkout.parseDraft('{not json'), null);
  assert.equal(checkout.parseDraft(JSON.stringify({ passengers: 'x' })), null);
  assert.equal(checkout.draftKey('92'), 'sh-checkout:92', 'per tour: another date keeps the draft');
});
