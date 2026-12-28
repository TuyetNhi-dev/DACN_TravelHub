/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs, plain } = require('./load-ts.cjs');

class ApiError extends Error {}
const decode = loadTs('src/lib/decode.ts', { '@/lib/api-client': { ApiError } });
const fares = loadTs('src/lib/tours/fare-classes.ts');
const tours = get => loadTs('src/services/tours.ts', { '@/lib/api-client': { apiGet: get }, '@/lib/decode': decode });
const bookings = loadTs('src/services/bookings.ts', {
  '@/lib/booking/deposit-decode': loadTs('src/lib/booking/deposit-decode.ts', { '@/lib/decode': decode }),
  '@/lib/api-client': {
    apiPost: async () => ({ data: { priceLines: [], subtotal: 2, discount: 0, total: 2, seatsLeft: 9, deposit: null,
      depositRefusal: null, fare: { code: 'super_saver', name: 'Siêu tiết kiệm', lastPurchaseDate: '2027-01-12' } } }),
  },
  '@/lib/decode': decode,
  '@/lib/booking/tour-program': loadTs('src/lib/booking/tour-program.ts', { '@/lib/decode': decode }),
});

const classes = [
  { code: 'standard', name: 'Tiêu chuẩn', adultPrice: 3_590_000, childPrice: null, lastPurchaseDate: null,
    seatsAvailable: 10 },
  { code: 'saver', name: 'Ưu đãi', adultPrice: 3_052_000, childPrice: null, lastPurchaseDate: '2027-01-28',
    seatsAvailable: 6 },
  { code: 'super_saver', name: 'Siêu tiết kiệm', adultPrice: 2_513_000, childPrice: null,
    lastPurchaseDate: '2027-01-12', seatsAvailable: 2 },
];
const departure = { adultPrice: 3_590_000, childPrice: null, infantPrice: 500_000, fares: classes };

test('the party gets the cheapest class whose limit still fits it, as the server chooses', () => {
  assert.equal(fares.cheapestFare(departure, 2).code, 'super_saver');
  assert.equal(fares.cheapestFare(departure, 3).code, 'saver');
  assert.equal(fares.cheapestFare(departure, 7).code, 'standard');
  assert.equal(fares.cheapestFare({ fares: null }, 1), null);
  assert.equal(fares.cheapestFare({}, 1), null);
});

test('the estimate uses that class; children pay its adult fare and infants keep theirs', () => {
  const priced = fares.pricedDeparture(departure, 4);
  assert.deepEqual([priced.adultPrice, priced.childPrice, priced.infantPrice], [3_052_000, null, 500_000]);
  assert.equal(fares.pricedDeparture({ ...departure, fares: null }, 4).adultPrice, 3_590_000);
});

test('the class label shows its last purchase day; the standard class just its name', () => {
  assert.equal(fares.fareLabel(classes[2]), 'Siêu tiết kiệm · bán đến 12/01');
  assert.equal(fares.fareLabel(classes[0]), 'Tiêu chuẩn');
  assert.equal(fares.fareNote(departure, 1), 'Giá hạng Siêu tiết kiệm · bán đến 12/01');
  assert.equal(fares.fareNote({ fares: null }, 1), null);
});

test('departures decode their open classes; an older API without them reads as not sold by class', async () => {
  const base = { id: '7', departureFrom: 'TP.HCM', departureDate: '2027-02-11', returnDate: '2027-02-13',
    capacity: 20, availableSeats: 10, adultPrice: 3_590_000, childPrice: null, infantPrice: null,
    isNonRefundable: false, status: 'open', isBookable: true, departurePoint: null };
  const detail = deps => ({ data: { tour: { id: '1', code: 'T', title: 'T', destination: 'D', departureFrom: null,
    durationDays: 3, durationNights: 2, transport: null, basePrice: 1, description: null, upcomingDepartureDates: [] },
  itinerary: [], departures: deps, images: [], inclusions: { included: [], excluded: [] }, holdMinutes: 10 } });
  const withFares = await tours(async () => detail([{ ...base, fares: classes }])).getTour('1');
  assert.deepEqual(plain(withFares.departures[0].fares), classes);
  const without = await tours(async () => detail([base])).getTour('1');
  assert.equal(without.departures[0].fares, null);
  await assert.rejects(tours(async () => detail([{ ...base, fares: [{ code: 1 }] }])).getTour('1'));
});

test('the quote names the class bought, and the confirmation sends it back', async () => {
  const quote = await bookings.quoteTourBooking({ departureId: '7', adultCount: 1, childCount: 0, infantCount: 0,
    promotionCode: null });
  assert.deepEqual(plain(quote.fare), { code: 'super_saver', name: 'Siêu tiết kiệm', lastPurchaseDate: '2027-01-12' });
  assert.equal(fares.quoteFareClass(quote), 'super_saver');
  assert.equal(fares.quoteFareClass(null), null);
  assert.equal(fares.quoteFareClass({ fare: null }), null);
  assert.equal(bookings.FARE_CLASS_CHANGED, 'fare_class_changed');
});

test('an order names the fare class it bought; older APIs and other services send none', () => {
  const row = { id: '7', code: 'SH1', serviceType: 'tour', status: 'pending', itemStatus: 'pending', title: 'T',
    subtitle: null, startDate: '2027-02-11', total: 1, createdAt: '2026-12-01T00:00:00Z', holdExpiresAt: null,
    customer: null, endDate: null, subtotal: 1, discountTotal: 0, supplierConfirmationCode: null, terms: null,
    priceLines: [], passengers: [], paidAt: null, canCancel: true, canPay: true, canPaySimulated: false,
    canPaySePay: false, cancellationQuote: null, nonRefundable: false };
  assert.equal(bookings.decodeBookingDetail({ ...row, fareClassName: 'Tiêu chuẩn' }).fareClassName, 'Tiêu chuẩn');
  assert.equal(bookings.decodeBookingDetail(row).fareClassName, null);
  assert.throws(() => bookings.decodeBookingDetail({ ...row, fareClassName: 3 }));
});
