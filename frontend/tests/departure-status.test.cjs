/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs, plain } = require('./load-ts.cjs');

const status = loadTs('src/lib/booking/departure-status.ts');
const label = (departure, item = 'confirmed') => plain(status.departureStatusLabel(departure, item));

test('a confirmed tour order shows where its departure stands', () => {
  assert.deepEqual(label('guaranteed'), { text: 'Đảm bảo khởi hành', tone: 'success' });
  assert.deepEqual(label('in_progress'), { text: 'Đang diễn ra', tone: 'info' });
  assert.deepEqual(label('completed', 'completed'), { text: 'Chuyến đi đã hoàn tất', tone: 'neutral' });
});

test('nothing is shown for open or closed departures, hotels and flights, or orders not travelling', () => {
  assert.equal(label('open'), null);
  assert.equal(label('closed'), null);
  assert.equal(label(null), null);
  assert.equal(label('guaranteed', 'cancelled'), null);
  assert.equal(label('guaranteed', 'pending'), null);
  assert.equal(label('cancelled', 'cancelled'), null);
});
