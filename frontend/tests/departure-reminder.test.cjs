/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const { loadTs } = require('./load-ts.cjs');

const decode = loadTs('src/lib/decode.ts', { '@/lib/api-client': { ApiError: Error } });
const adminDecode = loadTs('src/lib/admin/decode.ts', {
  '@/lib/decode': decode, '@/lib/tours/sellable': loadTs('src/lib/tours/sellable.ts'),
});
const labels = loadTs('src/lib/admin/labels.ts');

const departure = extra => ({
  id: '9', tourId: '2', tourCode: 'TOUR002', tourTitle: 'Sa Pa', branchId: '1', branchName: 'HN',
  departureLocationId: '3', departureFrom: 'Hà Nội', departureDate: '2026-12-20', returnDate: '2026-12-22',
  capacity: 20, reservedSeats: 4, minGuests: 10, adultPrice: 1, childPrice: null, infantPrice: null,
  isNonRefundable: false, status: 'open', canEdit: true, cancelReason: null, ...extra,
});

test('departures carry the meeting point and time, empty when the API leaves them out', () => {
  const set = adminDecode.decodeDeparture(departure({ meetingPoint: 'Nhà hát Lớn', meetingTime: '05:30' }));
  assert.equal(set.meetingPoint, 'Nhà hát Lớn');
  assert.equal(set.meetingTime, '05:30');
  const unset = adminDecode.decodeDeparture(departure({}));
  assert.equal(unset.meetingPoint, null);
  assert.equal(unset.meetingTime, null);
});

test('departures carry paid guests and the sales close days the departure screens rely on', () => {
  const decoded = adminDecode.decodeDeparture(departure({ paidGuests: 7, salesCloseDays: 3 }));
  assert.equal(decoded.paidGuests, 7);
  assert.equal(decoded.salesCloseDays, 3);
  const older = adminDecode.decodeDeparture(departure({}));
  assert.equal(older.paidGuests, 0);
  assert.equal(older.salesCloseDays, 2);
});

test('the test send is ADMIN-only, tour-only, and has its own audit label', () => {
  const panel = readFileSync('src/components/admin/ReminderPreviewPanel.tsx', 'utf8');
  assert.match(panel, /context\.role !== ADMIN_ROLE \|\| booking\.serviceType !== "tour"/);
  assert.match(panel, /không gửi khách/);
  const action = [...labels.AUDIT_ACTIONS].find(item => item.value === 'booking.reminder_preview');
  assert.equal(action.label, 'Gửi thử email nhắc khởi hành');
});

test('the create and edit forms share the meeting fields, and empty inputs are sent as null', () => {
  const fields = loadTs('src/components/admin/departures/MeetingFields.tsx', {
    '@/components/services/ServiceFields': { FieldShell: () => null }, 'react/jsx-runtime': { jsx: () => null },
  });
  assert.deepEqual({ ...fields.meetingInput({ point: '  Nhà hát Lớn ', time: '05:30' }) },
    { meetingPoint: 'Nhà hát Lớn', meetingTime: '05:30' });
  assert.deepEqual({ ...fields.meetingInput(fields.EMPTY_MEETING) }, { meetingPoint: null, meetingTime: null });
  for (const form of ['TourDeparturesSection', 'DepartureEditPanel']) {
    assert.match(readFileSync(`src/components/admin/departures/${form}.tsx`, 'utf8'), /<MeetingFields /);
  }
});
