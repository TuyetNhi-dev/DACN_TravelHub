/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs } = require('./load-ts.cjs');

const hold = loadTs('src/lib/booking/hold.ts');

const DEADLINE = '2026-12-07T08:10:00Z';
const at = iso => Date.parse(iso);

test('the wording uses the minutes the API sends', () => {
  assert.equal(hold.holdRuleText(15),
    'Sau khi bấm Giữ chỗ, chỗ được giữ 15 phút để bạn thanh toán; quá thời gian, chỗ tự nhả và đơn hết hạn.');
  assert.equal(hold.holdButtonHint(10), 'Giữ chỗ 10 phút để thanh toán');
  assert.match(hold.unpaidExpiryText(10), /^Đơn tour chưa thanh toán tự hết hạn sau 10 phút/);
});

test('a device clock 5 minutes fast still shows the time the server allows', () => {
  const serverNow = '2026-12-07T08:00:00Z';
  const deviceNow = at('2026-12-07T08:05:00Z');
  const offset = hold.clockOffsetMs(serverNow, deviceNow);
  assert.equal(hold.secondsLeft(DEADLINE, deviceNow, offset), 600);
  assert.equal(hold.secondsLeft(DEADLINE, deviceNow + 61_000, offset), 539);
});

test('without serverNow the device clock is used, and the count never goes below zero', () => {
  assert.equal(hold.clockOffsetMs(null, Date.now()), 0);
  assert.equal(hold.clockOffsetMs('not a date', Date.now()), 0);
  assert.equal(hold.secondsLeft(DEADLINE, at('2026-12-07T08:09:59.200Z'), 0), 1);
  assert.equal(hold.secondsLeft(DEADLINE, at('2026-12-07T08:30:00Z'), 0), 0);
});

test('the warning starts at two minutes and ends at expiry', () => {
  assert.equal(hold.isHoldWarning(121), false);
  assert.equal(hold.isHoldWarning(120), true);
  assert.equal(hold.isHoldWarning(1), true);
  assert.equal(hold.isHoldWarning(0), false);
});

test('the screen reader hears only the changes: warning, then expired', () => {
  assert.equal(hold.holdAnnouncement(null), '');
  assert.equal(hold.holdAnnouncement(300), '');
  assert.match(hold.holdAnnouncement(120), /Còn dưới 2 phút/);
  assert.equal(hold.holdAnnouncement(90), hold.holdAnnouncement(30), 'same text while warning, so it is not repeated');
  assert.equal(hold.holdAnnouncement(0), 'Hết thời gian giữ chỗ.');
});

test('"Đặt lại" goes back to the tour, or to the tour list without one', () => {
  assert.equal(hold.rebookHref('92'), '/tour/92');
  assert.equal(hold.rebookHref(null), '/tour');
});
