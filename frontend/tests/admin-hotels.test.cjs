/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs, plain } = require('./load-ts.cjs');

const forms = loadTs('src/lib/admin/forms.ts');
const hotels = loadTs('src/lib/admin/hotels.ts', { '@/lib/admin/forms': forms });
const decode = loadTs('src/lib/decode.ts', { '@/lib/api-client': { ApiError: Error } });
const hotelDecode = loadTs('src/lib/admin/hotel-decode.ts', { '@/lib/decode': decode });
const nav = loadTs('src/lib/admin/nav.ts');

const offer = (id, validFrom, validTo, status = 'active') =>
  ({ id, validFrom, validTo, nightlyPrice: 900000, terms: null, isNonRefundable: false, status });
const form = (validFrom, validTo, status = 'active') =>
  ({ ...hotels.EMPTY_OFFER_FORM, validFrom, validTo, nightlyPrice: '900000', status });

test('ranges sharing a night overlap; back-to-back ranges do not (same rule as the server)', () => {
  const offers = [offer('1', '2027-01-01', '2027-01-10')];
  assert.equal(hotels.overlappingOffer(offers, form('2027-01-11', '2027-01-20')), null);
  assert.equal(hotels.overlappingOffer(offers, form('2027-01-10', '2027-01-20'))?.id, '1');
  assert.equal(hotels.overlappingOffer(offers, form('2026-12-01', '2027-02-01'))?.id, '1');
});

test('the edited range, switched-off ranges and a switched-off form never count as overlaps', () => {
  const offers = [offer('1', '2027-01-01', '2027-01-10'), offer('2', '2027-01-05', '2027-01-20', 'disabled')];
  assert.equal(hotels.overlappingOffer(offers, form('2027-01-01', '2027-01-08'), '1'), null);
  assert.equal(hotels.overlappingOffer(offers, form('2027-01-01', '2027-01-08', 'disabled')), null);
  assert.equal(hotels.overlappingOffer(offers, form('2027-01-15', '2027-01-25')), null);
  assert.equal(hotels.overlappingOffer(offers, form('', '2027-01-25')), null);
});

test('offer form sends a typed price and maps an expired range to active for editing', () => {
  const input = hotels.toSaveOfferInput({ ...form('2027-01-01', '2027-01-10'), nightlyPrice: '1.200.000', terms: ' ' });
  assert.deepEqual(plain(input), {
    validFrom: '2027-01-01', validTo: '2027-01-10', nightlyPrice: 1200000, terms: null, isNonRefundable: false,
    status: 'active',
  });
  assert.equal(hotels.offerFormFrom(offer('3', '2026-01-01', '2026-01-31', 'expired')).status, 'active');
  assert.equal(hotels.offerFormFrom(offer('4', '2026-01-01', '2026-01-31', 'disabled')).status, 'disabled');
});

test('hotel form round-trips a hotel; no star rating stays null instead of 0', () => {
  const hotel = {
    id: '9', name: 'Khách sạn A', locationId: '22', address: null, description: 'Gần biển', starRating: null,
    status: 'inactive', roomTypes: [], canEdit: true,
  };
  const formValues = hotels.hotelFormFrom(hotel);
  assert.equal(formValues.starRating, '');
  assert.deepEqual(plain(hotels.toSaveHotelInput({ ...formValues, name: ' Khách sạn A ' })), {
    name: 'Khách sạn A', locationId: '22', address: null, description: 'Gần biển', starRating: null,
    status: 'inactive',
  });
  assert.equal(hotels.toSaveRoomTypeInput({ name: ' Deluxe ', maxGuests: '3', description: '' }).maxGuests, 3);
  assert.equal(hotels.hotelEditHref('9'), '/admin/hotels/9');
  assert.equal(hotels.hotelPageCount(21), 2);
});

test('decoder refuses an unknown status instead of rendering a missing badge', () => {
  const row = { id: '1', name: 'A', locationName: 'Huế', starRating: 4, status: 'active', roomTypeCount: 2,
    lowestNightlyPrice: null };
  assert.equal(hotelDecode.decodeHotelSummary(row).status, 'active');
  assert.throws(() => hotelDecode.decodeHotelSummary({ ...row, status: 'deleted' }));
});

test('the hotel menu item shows only with the nationwide viewNationwide capability', () => {
  const caps = {
    manageCatalog: true, viewAudit: true, manageStaff: false, viewNationwide: false, manageNationwide: false,
  };
  const hrefs = c => plain(nav.visibleNav(c)).flatMap(group => group.items.map(item => item.href));
  const nationwideOnly = ['/admin/hotels', '/admin/flight-deals'];
  assert.ok(nationwideOnly.every(href => !hrefs(caps).includes(href)));
  assert.ok(nationwideOnly.every(href => hrefs({ ...caps, viewNationwide: true }).includes(href)));
  assert.deepEqual(plain(nav.adminBreadcrumb('/admin/hotels/new')).map(c => c.label),
    ['Quản trị', 'Khách sạn', 'Thêm khách sạn']);
});
