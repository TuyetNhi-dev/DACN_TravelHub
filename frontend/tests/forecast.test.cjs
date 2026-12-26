/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs, plain } = require('./load-ts.cjs');

const decode = loadTs('src/lib/decode.ts', { '@/lib/api-client': { ApiError: Error } });
const forecast = loadTs('src/lib/admin/forecast.ts');
const adminDecode = loadTs('src/lib/admin/decode.ts', {
  '@/lib/decode': decode, '@/lib/tours/sellable': loadTs('src/lib/tours/sellable.ts'),
});
const service = loadTs('src/services/admin-forecasts.ts', {
  '@/lib/api-client': { apiGet: async () => ({}), apiPost: async () => ({}) }, '@/lib/decode': decode,
  '@/lib/admin/decode': adminDecode,
});

const row = { method: 'pickup', predicted: 6.4, low: 4, high: 8, risk: 'high', riskProbability: 0.62, paidNow: 3,
  daysBefore: 12, basis: 'tour', trainedOnSimulated: true, computedAt: '2026-12-26T19:00:00Z' };

test('a forecast reads as guests with its range, or says there is not enough data', () => {
  assert.equal(forecast.forecastText(row), '6 khách (4–8)');
  assert.equal(forecast.forecastText({ ...row, predicted: null, low: null, high: null }),
    'Chưa đủ dữ liệu để dự báo');
  assert.equal(forecast.forecastText(null), 'Chưa có dự báo');
  assert.deepEqual(plain(forecast.RISK_LABELS.high), { label: 'Nguy cơ thiếu khách cao', tone: 'danger' });
  assert.equal(forecast.RISK_LABELS.low.tone, 'success');
  assert.match(forecast.SIMULATED_NOTE, /dữ liệu mô phỏng/);
  assert.equal(forecast.forecastHref('9'), '/admin/departures/9/du-bao');
});

test('the forecast decoder keeps a missing forecast as null and refuses an unknown risk', () => {
  assert.equal(adminDecode.decodeForecast(null), null);
  assert.deepEqual(plain(adminDecode.decodeForecast(row)), row);
  assert.equal(adminDecode.decodeForecast({ ...row, risk: null, predicted: null, low: null, high: null }).risk, null);
  assert.throws(() => adminDecode.decodeForecast({ ...row, risk: 'extreme' }));
});

test('the detail carries the real curve and the forecast', () => {
  const detail = plain(service.decodeForecastDetail({ departureId: '9', tourCode: 'T1', tourTitle: 'Tour Huế',
    departureDate: '2027-01-07', capacity: 20, minGuests: 10,
    actual: [{ daysBefore: 40, cumulativePaid: 2 }], forecast: row }));
  assert.deepEqual(detail.actual, [{ daysBefore: 40, cumulativePaid: 2 }]);
  assert.equal(detail.forecast.predicted, 6.4);
});

test('the chart puts days before on x (furthest left) and guests on y, with the band at departure', () => {
  const chart = plain(forecast.forecastChart({ capacity: 20, minGuests: 10,
    actual: [{ daysBefore: 40, cumulativePaid: 2 }, { daysBefore: 20, cumulativePaid: 6 }],
    forecast: { ...row, predicted: 10, low: 8, high: 12, paidNow: 6, daysBefore: 20 } }, 248, 148));
  // Inner box 200 × 100 from (24, 24): x(40) = 24, x(20) = 124, x(0) = 224; y(v) = 124 − 5v.
  assert.equal(chart.actualPath, 'M24,114 H124 V94');
  assert.equal(chart.forecastPath, 'M124,94 L224,74');
  assert.equal(chart.bandPath, 'M124,94 L224,64 L224,84 Z');
  assert.equal(chart.minY, 74);
  assert.equal(chart.capacityY, 24);
  assert.equal(chart.maxDays, 40);
});

test('the chart has no forecast lines when there is no number', () => {
  const chart = plain(forecast.forecastChart({ capacity: 20, minGuests: 10, actual: [],
    forecast: { ...row, predicted: null, low: null, high: null, paidNow: 0, daysBefore: 12 } }, 248, 148));
  assert.equal(chart.forecastPath, null);
  assert.equal(chart.bandPath, null);
  assert.equal(chart.actualPath, null);
  assert.equal(chart.maxDays, 30);
});

test('the dashboard card counts the next 14 days and links to the filtered list', () => {
  assert.deepEqual(plain(forecast.atRiskRange('2026-12-26')), { from: '2026-12-27', to: '2027-01-09' });
  assert.equal(forecast.AT_RISK_HREF, '/admin/departures?atRisk=1');
});
