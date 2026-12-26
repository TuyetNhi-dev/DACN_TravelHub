/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs, plain } = require('./load-ts.cjs');

const format = loadTs('src/lib/format.ts');
const forms = loadTs('src/lib/admin/forms.ts');
const sellable = loadTs('src/lib/tours/sellable.ts');
const lib = loadTs('src/lib/admin/departures.ts', {
  '@/lib/admin/forms': forms, '@/lib/format': format, '@/lib/tours/sellable': sellable,
});

const departure = (changes = {}) => ({
  id: '11', tourId: '5', tourCode: 'SH-MB-003', tourTitle: 'Hạ Long', branchId: '1', branchName: 'Hà Nội',
  departureLocationId: '8', departureFrom: 'Hà Nội', departureDate: '2026-12-05', returnDate: '2026-12-06',
  capacity: 20, reservedSeats: 4, minGuests: 6, adultPrice: 4590000, childPrice: null, infantPrice: null,
  isNonRefundable: false, status: 'open', canEdit: true, salesCloseDays: 2,
  ...changes,
});

test('status actions mirror DepartureStatus.Next and the date checks of DepartureRules.CheckTransition', () => {
  const today = '2026-11-30';
  const statuses = changes => plain(lib.departureActions(departure(changes), today)).map(action => action.status);
  assert.deepEqual(statuses({}), ['closed', 'guaranteed', 'cancelled']);
  assert.deepEqual(statuses({ status: 'closed' }), ['open', 'guaranteed', 'cancelled']);
  assert.deepEqual(statuses({ status: 'closed', departureDate: today }), ['guaranteed', 'in_progress', 'cancelled']);
  assert.deepEqual(statuses({ status: 'guaranteed' }), ['closed', 'cancelled']);
  assert.deepEqual(statuses({ status: 'guaranteed', departureDate: today }), ['closed', 'in_progress', 'cancelled']);
  assert.deepEqual(statuses({ status: 'in_progress', departureDate: '2026-11-29' }), []);
  assert.deepEqual(statuses({ status: 'in_progress', departureDate: '2026-11-29', returnDate: today }), ['completed']);
  assert.deepEqual(statuses({ status: 'completed' }), []);
  assert.deepEqual(statuses({ status: 'cancelled' }), []);
  const needsReason = changes => plain(lib.departureActions(departure(changes), today))
    .filter(action => action.needsReason).map(action => action.status);
  assert.deepEqual(needsReason({ paidGuests: 6 }), ['cancelled']);
});

test('guaranteeing shows paid guests against the minimum and asks for a reason only below it', () => {
  const today = '2026-11-30';
  const guarantee = changes => plain(lib.departureActions(departure(changes), today))
    .find(action => action.status === 'guaranteed');
  assert.deepEqual(guarantee({ paidGuests: 3 }),
    { status: 'guaranteed', label: 'Đảm bảo khởi hành (3/6 khách đã thanh toán)', needsReason: true });
  assert.deepEqual(guarantee({ paidGuests: 6 }),
    { status: 'guaranteed', label: 'Đảm bảo khởi hành (6/6 khách đã thanh toán)', needsReason: false });
  const close = plain(lib.departureActions(departure({ paidGuests: 3 }), today))
    .find(action => action.status === 'closed');
  assert.equal(close.label, 'Chốt danh sách / Ngừng bán');
});

test('only departures before the trip can be edited', () => {
  for (const status of ['open', 'closed', 'guaranteed']) assert.equal(lib.isEditable(departure({ status })), true);
  for (const status of ['in_progress', 'completed', 'cancelled']) {
    assert.equal(lib.isEditable(departure({ status })), false);
  }
});

test('seat summary flags a group still below its minimum size', () => {
  assert.deepEqual(plain(lib.seatSummary(departure())), { text: '4 / 20 chỗ đã đặt', belowMinimum: true });
  assert.equal(lib.seatSummary(departure({ reservedSeats: 6 })).belowMinimum, false);
});

test('edit form round-trips a departure and the update leaves out the departure point', () => {
  const form = lib.termsFormFrom(departure());
  assert.equal(form.childPrice, '');
  assert.equal(form.infantPrice, '');
  assert.deepEqual(plain(lib.toUpdateTerms({ ...form, capacity: '25', childPrice: '3.440.000' })), {
    operatingBranchId: '1', capacity: 25, minGuests: 6, adultPrice: 4590000, childPrice: 3440000,
    infantPrice: null, isNonRefundable: false, salesCloseDays: 2,
  });
  assert.equal(lib.toUpdateTerms({ ...form, salesCloseDays: '5' }).salesCloseDays, 5);
  // The "giá ưu đãi" checkbox survives the round trip.
  assert.equal(lib.toUpdateTerms(lib.termsFormFrom(departure({ isNonRefundable: true }))).isNonRefundable, true);
  // An empty infant price means "no infants", never 0; a typed 0 is a real free fare.
  assert.equal(lib.toUpdateTerms({ ...form, infantPrice: '0' }).infantPrice, 0);
});

test('a new departure starts from the tour branch and base price', () => {
  const form = plain(lib.newTermsForm({ branchId: '3', basePrice: 2390000 }));
  assert.equal(form.operatingBranchId, '3');
  assert.equal(form.adultPrice, '2390000');
  assert.equal(form.departureLocationId, '');
  // Sales close 2 days before departure unless staff change it (migration 026).
  assert.equal(form.salesCloseDays, '2');
});

test('manifest summary counts guests and explains seats held outside the listed orders', () => {
  const paid = { adults: 2, children: 1, infants: 1, status: 'confirmed', passengers: [] };
  const holding = { adults: 1, children: 0, infants: 0, status: 'pending', passengers: [] };
  const manifest = {
    departure: departure({ reservedSeats: 7, minGuests: 6 }), bookings: [paid, holding], totalGuests: 4,
  };
  assert.deepEqual(plain(lib.manifestSummary(manifest)), {
    guests: 4, adults: 3, children: 1, infants: 1, bookings: 2, paidBookings: 1, belowMinimum: false,
    heldOutsideList: 3,
  });
  const empty = { departure: departure({ reservedSeats: 0 }), bookings: [], totalGuests: 0 };
  assert.deepEqual(plain(lib.manifestSummary(empty)), {
    guests: 0, adults: 0, children: 0, infants: 0, bookings: 0, paidBookings: 0, belowMinimum: true, heldOutsideList: 0,
  });
  assert.equal(lib.manifestHref('11'), '/admin/departures/11/manifest');
});

test('passenger types read in Vietnamese, unknown codes stay visible', () => {
  assert.equal(lib.passengerTypeLabel('adult'), 'Người lớn');
  assert.equal(lib.passengerTypeLabel('infant'), 'Em bé');
  assert.equal(lib.passengerTypeLabel('senior'), 'senior');
});

test('bulk result names the skipped dates in Vietnamese format', () => {
  assert.equal(lib.bulkResultMessage({ created: 5, skippedDates: [] }), 'Đã tạo 5 lịch khởi hành.');
  assert.equal(lib.bulkResultMessage({ created: 3, skippedDates: ['2026-12-05', '2026-12-12'] }),
    'Đã tạo 3 lịch khởi hành. Bỏ qua 2 ngày đã có lịch: 05/12/2026, 12/12/2026.');
  assert.equal(lib.departuresOfTourHref('5'), '/admin/departures?tourId=5');
});

test('changing the meeting point or time of a departure with paid orders warns who will be emailed', () => {
  const paid = departure({ meetingPoint: 'Nhà hát Lớn', meetingTime: '05:30', paidBookings: 3 });
  assert.equal(lib.meetingChangeWarning(paid, { point: ' Nhà hát Lớn ', time: '05:30' }), null);
  assert.equal(lib.meetingChangeWarning(paid, { point: 'Công viên 23/9', time: '05:30' }),
    'Sẽ gửi thông báo cho 3 khách đã thanh toán.');
  assert.equal(lib.meetingChangeWarning(paid, { point: 'Nhà hát Lớn', time: '' }),
    'Sẽ gửi thông báo cho 3 khách đã thanh toán.');
  assert.equal(lib.meetingChangeWarning({ ...paid, paidBookings: 0 }, { point: 'Khác', time: '06:00' }), null);
});
