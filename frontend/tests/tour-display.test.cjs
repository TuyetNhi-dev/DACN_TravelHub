/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs, plain } = require('./load-ts.cjs');

const format = loadTs('src/lib/format.ts');
const lunar = loadTs('src/lib/calendar/lunar.ts');
const holidays = loadTs('src/lib/calendar/vn-holidays.ts', { '@/lib/calendar/lunar': lunar });
const lib = loadTs('src/lib/tours/display.ts', {
  '@/lib/tours/sellable': loadTs('src/lib/tours/sellable.ts'),
  '@/lib/format': format, '@/lib/media': {}, '@/lib/calendar/vn-holidays': holidays, '@/lib/calendar/lunar': lunar,
});
const filters = changes => ({ ...lib.EMPTY_TOUR_FILTERS, ...changes });
const tour = (id, destination, price, days, dates = []) => ({
  id, code: id, title: 'Tour ' + destination, destination, departureFrom: 'TP. Hồ Chí Minh',
  durationDays: days, durationNights: days - 1, transport: null, basePrice: price, upcomingDepartureDates: dates,
});
const tours = [
  tour('A', 'Đà Nẵng', 5_000_000, 3, ['2026-12-01']),
  tour('B', 'Sa Pa', 7_000_000, 4),
  tour('C', 'Phú Quốc', 9_000_000, 6),
];

test('no chips without filters; sort alone is not a filter chip', () => {
  assert.deepEqual(plain(lib.activeTourFilters(filters({ sort: 'low', query: '   ' }))), []);
});

test('one chip per active filter, in panel order, with readable labels', () => {
  const chips = lib.activeTourFilters(filters({
    query: ' sapa ', destination: 'Sa Pa', date: '2026-12-01', duration: 'medium', maxPrice: '7000000',
  }));
  assert.deepEqual(plain(chips.map(chip => chip.key)), ['query', 'destination', 'date', 'duration', 'maxPrice']);
  assert.equal(chips[0].label, '“sapa”');
  assert.equal(chips[2].label, 'Khởi hành 01/12/2026');
  assert.equal(chips[3].label, '4 – 5 ngày');
  assert.match(chips[4].label, /^Đến 7\.000\.000/);
});

test('every chip key resets to the empty filter value', () => {
  for (const chip of lib.activeTourFilters(filters({ query: 'x', destination: 'y', date: '2026-12-01',
    duration: 'long', maxPrice: '1' })))
    assert.equal(typeof lib.EMPTY_TOUR_FILTERS[chip.key], 'string');
});

test('filters combine search without accents, duration, price and departure date', () => {
  const ids = changes => plain(lib.filterTours(tours, filters(changes)).map(t => t.id));
  assert.deepEqual(ids({ query: 'da nang' }), ['A']);
  assert.deepEqual(ids({ query: 'DaNang' }), ['A'], 'spaces are ignored like the server search');
  assert.deepEqual(ids({ duration: 'short' }), ['A']);
  assert.deepEqual(ids({ duration: 'medium' }), ['B']);
  assert.deepEqual(ids({ duration: 'long' }), ['C']);
  assert.deepEqual(ids({ maxPrice: '7000000', sort: 'high' }), ['B', 'A']);
  assert.deepEqual(ids({ date: '2026-12-01' }), ['A']);
});

test('a departure row names the holidays its trip touches, not every mùng 1 or rằm', () => {
  assert.deepEqual(plain(lib.tripHolidayNames({ departureDate: '2026-12-31', returnDate: '2027-01-02' })),
    ['Tết Dương lịch']);
  assert.deepEqual(plain(lib.tripHolidayNames({ departureDate: '2026-12-08', returnDate: '2026-12-10' })), []);
});

test('departure rows show the lunar date, mùng 1 Tết included', () => {
  assert.equal(lib.lunarDateLabel('2025-01-29'), 'Âm lịch 1/1');
  assert.equal(lib.lunarDateLabel('2025-07-25'), 'Âm lịch 1/6 nhuận');
});

test('the run note shows the minimum only on open departures needing more than one guest, and guaranteed trips', () => {
  assert.equal(lib.departureRunText({ status: 'open', minGuests: 10 }), 'Cần tối thiểu 10 khách để khởi hành');
  assert.equal(lib.departureRunText({ status: 'open', minGuests: 1 }), null);
  assert.equal(lib.departureRunText({ status: 'open', minGuests: 0 }), null);
  assert.equal(lib.departureRunText({ status: 'closed', minGuests: 10 }), null);
  assert.equal(lib.departureRunText({ status: 'guaranteed', minGuests: 10 }),
    'Đảm bảo khởi hành – chuyến chắc chắn đi');
});

test('the seat cell never repeats itself: guaranteed trips leave it to the run note', () => {
  const departure = changes => ({ status: 'open', isBookable: true, availableSeats: 5, capacity: 20, ...changes });
  assert.equal(lib.departureSeatText(departure()), 'Còn 5/20 chỗ');
  // Guaranteed departures are still on sale, so their seats show like an open one's.
  assert.equal(lib.departureSeatText(departure({ status: 'guaranteed' })), 'Còn 5/20 chỗ');
  assert.equal(lib.departureSeatText(departure({ status: 'guaranteed', isBookable: false })),
    'Không nhận đặt · Còn 5/20 chỗ');
  assert.equal(lib.departureSeatText(departure({ status: 'closed', isBookable: false })), 'Ngừng nhận khách');
  assert.equal(lib.departureSeatText(departure({ isBookable: false, availableSeats: 0 })), 'Hết chỗ');
  // Open with seats left but no longer taking orders (leaves today): the count alone would look bookable.
  assert.equal(lib.departureSeatText(departure({ isBookable: false })), 'Không nhận đặt · Còn 5/20 chỗ');
});

test('result cards show the tour code only when the customer searched by code', () => {
  assert.equal(lib.searchedByCode('SH-MB-008', 'SH-MB-008'), true);
  assert.equal(lib.searchedByCode('mb008', 'SH-MB-008'), true);
  assert.equal(lib.searchedByCode('sh-mb', 'SH-MB-008'), true);
  assert.equal(lib.searchedByCode('Hà Giang', 'SH-MB-008'), false);
  // Plain words that sit inside codes (TOUR014, SEA008) are not a code search.
  assert.equal(lib.searchedByCode('tour', 'TOUR014'), false);
  assert.equal(lib.searchedByCode('sea', 'SEA008'), false);
  assert.equal(lib.searchedByCode('', 'SH-MB-008'), false);
});

test('the last booking day is shown while the departure is on sale', () => {
  assert.equal(lib.lastBookingText({ lastBookingDate: '2027-01-07' }), 'Nhận khách đến hết ngày 07/01/2027');
  assert.equal(lib.lastBookingText({ lastBookingDate: null }), null);
});
