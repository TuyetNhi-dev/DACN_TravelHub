/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs, plain } = require('./load-ts.cjs');

const lib = loadTs('src/lib/tours/weather.ts');
const decode = loadTs('src/lib/decode.ts', { '@/lib/api-client': { ApiError: class extends Error {} } });
const service = apiGet =>
  loadTs('src/services/weather.ts', { '@/lib/api-client': { apiGet }, '@/lib/decode': decode });

const month = { month: 2, fromYear: 2023, toYear: 2025, tempMax: 25, tempMin: 14, rainyDayPercent: 10,
  icon: 'clear', summary: 'Ít mưa' };
const report = { place: 'Đà Lạt', mode: 'monthly', days: [], month, sourceName: 'Open-Meteo.com',
  sourceUrl: 'https://open-meteo.com/', licenseUrl: 'https://creativecommons.org/licenses/by/4.0/' };

test('temperatures read low to high and tolerate a missing value', () => {
  assert.equal(lib.temperatureRange(27, 18), '18–27°C');
  assert.equal(lib.temperatureRange(27, null), '27°C');
  assert.equal(lib.temperatureRange(null, null), 'Chưa có nhiệt độ');
  assert.equal(lib.rainChanceLabel(40), 'Khả năng mưa 40%');
});

test('a monthly average says it is a past-years reference, not a forecast', () => {
  assert.equal(lib.monthlyTitle(month), 'Thời tiết trung bình tháng 2');
  assert.match(lib.monthlyNote(month), /2023–2025, chỉ để tham khảo/);
});

test('a trip longer than the forecast says how many days are covered', () => {
  assert.equal(lib.tripDayCount('2026-12-20', '2026-12-23'), 4);
  assert.equal(lib.missingDaysNote(2, 4), 'Dự báo mới có 2/4 ngày của chuyến đi.');
  assert.equal(lib.missingDaysNote(4, 4), null);
});

test('every icon has a picture', () => {
  for (const icon of ['clear', 'partly-cloudy', 'cloudy', 'fog', 'drizzle', 'rain', 'snow', 'thunderstorm'])
    assert.ok(lib.weatherEmoji(icon));
});

test('the service asks for the departure dates and decodes the report', async () => {
  let path = '';
  const result = await service(async url => { path = url; return { data: report }; })
    .getTourWeather('7', '2027-02-10', '2027-02-12');
  assert.equal(path, '/api/tours/7/weather?from=2027-02-10&to=2027-02-12');
  assert.deepEqual(plain(result), report);
});

test('no content (204) means hide the box', async () => {
  assert.equal(await service(async () => null).getTourWeather('7', '2027-02-10', '2027-02-12'), null);
});

test('an unknown icon is rejected instead of rendered', async () => {
  const bad = { data: { ...report, month: { ...month, icon: 'tornado' } } };
  await assert.rejects(service(async () => bad).getTourWeather('7', '2027-02-10', '2027-02-12'));
});
