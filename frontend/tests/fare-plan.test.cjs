/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs, plain } = require('./load-ts.cjs');

class ApiError extends Error {}
const decode = loadTs('src/lib/decode.ts', { '@/lib/api-client': { ApiError } });
const plan = loadTs('src/lib/admin/fare-plan.ts', { '@/lib/decode': decode });
const adminDecode = loadTs('src/lib/admin/decode.ts', {
  '@/lib/decode': decode, '@/lib/tours/sellable': loadTs('src/lib/tours/sellable.ts'),
});

const row = { code: 'super_saver', name: 'Siêu tiết kiệm', adultPrice: 2_513_000, lastPurchaseDate: '2027-01-12',
  forecastDemand: 4.25, protectionLevel: 9, sold: 1, state: 'at_limit' };
const allocation = { departureId: '7', enabled: true, computedAt: '2026-12-28T19:00:00Z', seatsLeft: 9,
  classes: [row] };

test('the allocation block decodes each class with its state, and a departure without classes is empty', () => {
  const value = plan.decodeFareAllocation(allocation);
  assert.deepEqual(plain(value.classes[0]), row);
  assert.equal(value.enabled, true);
  assert.equal(plan.decodeFareAllocation({ ...allocation, classes: [], computedAt: null }).classes.length, 0);
  assert.throws(() => plan.decodeFareAllocation({ ...allocation, classes: [{ ...row, state: 'closed' }] }));
});

test('states read in Vietnamese with a tone; missing demand reads as a dash', () => {
  assert.deepEqual(plain(plan.FARE_STATE_LABELS.at_limit), { label: 'Chạm giới hạn', tone: 'warning' });
  assert.equal(plan.FARE_STATE_LABELS.sales_ended.label, 'Hết hạn mua');
  assert.equal(plan.FARE_STATE_LABELS.on_sale.label, 'Đang bán');
  assert.equal(plan.demandText(null), '—');
  assert.equal(plan.demandText(4.25), '4,3');
  assert.match(plan.FARE_PLAN_SUGGESTION, /Chế độ gợi ý/);
});

test('the protecting badge and the dashboard card show only when the API sends them', () => {
  const departure = { id: '7', tourId: '1', tourCode: 'T', tourTitle: 'T', branchId: '1', branchName: 'HN',
    departureLocationId: '1', departureFrom: 'HN', departureDate: '2027-02-11', returnDate: '2027-02-13',
    capacity: 20, reservedSeats: 11, minGuests: 10, adultPrice: 1, childPrice: null, infantPrice: null,
    isNonRefundable: false, status: 'open', canEdit: true };
  assert.equal(adminDecode.decodeDeparture({ ...departure, protectingHighFares: true }).protectingHighFares, true);
  assert.equal(adminDecode.decodeDeparture(departure).protectingHighFares, false);
  assert.equal(plan.PROTECTING_LABEL, 'Đang giữ chỗ cho giá cao');

  const dashboard = { ordersToday: 0, revenueThisMonth: 0, revenueLastMonth: 0, revenueChangePercent: null,
    pendingItems: 0, occupancyPercent: null, upcoming: [], revenueByRegion: [] };
  assert.equal(adminDecode.decodeDashboard(dashboard).fareClasses, null);
  const card = adminDecode.decodeDashboard({ ...dashboard, fareClasses: { protectingDepartures: 2,
    revenueByClass: [{ code: 'standard', name: 'Tiêu chuẩn', revenue: 1_000 }] } }).fareClasses;
  assert.deepEqual(plain(card), { protectingDepartures: 2,
    revenueByClass: [{ code: 'standard', name: 'Tiêu chuẩn', revenue: 1_000 }] });
});

test('the forecast page shows the unconstrained demand next to guests expected, only when the API sends it', () => {
  const forecast = loadTs('src/lib/admin/forecast.ts');
  const row = { method: 'pickup', predicted: 12, low: 5, high: 12, risk: 'low', riskProbability: 0, paidNow: 0,
    daysBefore: 45, basis: 'tour', trainedOnSimulated: true, computedAt: '2026-12-28T16:53:33Z' };
  const decoded = adminDecode.decodeForecast({ ...row, demand: 21.48, demandLow: 15, demandHigh: 29 });
  assert.equal(forecast.forecastText(decoded), '12 khách (5–12)');
  assert.equal(forecast.demandText(decoded), '21 khách (15–29)');
  assert.equal(forecast.demandText(adminDecode.decodeForecast(row)), null);
  assert.equal(adminDecode.decodeForecast(row).demand, undefined);
  assert.match(forecast.DEMAND_NOTE, /min\(nhu cầu, số chỗ\)/);
});
