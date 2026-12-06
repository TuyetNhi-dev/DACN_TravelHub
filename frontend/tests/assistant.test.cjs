/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs, plain } = require('./load-ts.cjs');

const format = loadTs('src/lib/format.ts');
const assistant = loadTs('src/lib/assistant.ts', { '@/lib/format': format }, { Intl, Date });

const line = (id, role, text, extra = {}) => ({
  id, role, text, sentAt: '2026-12-06T03:00:00Z', tours: [], sources: [], followUps: [], ...extra,
});

test('a question must have text and fit the server limit', () => {
  assert.equal(assistant.canSend(''), false);
  assert.equal(assistant.canSend('   '), false);
  assert.ok(assistant.canSend('Tour Đà Lạt'));
  assert.ok(assistant.canSend('a'.repeat(500)));
  assert.equal(assistant.canSend('a'.repeat(501)), false);
});

test('history keeps the last six lines and clips long answers', () => {
  const lines = Array.from({ length: 9 }, (_, i) => line(i, i % 2 ? 'assistant' : 'user', 'Dòng ' + i));
  lines.push(line(9, 'assistant', 'x'.repeat(2000)));
  const history = plain(assistant.buildHistory(lines));
  assert.equal(history.length, assistant.MAX_HISTORY_ITEMS);
  assert.deepEqual(history[0], { role: 'user', text: 'Dòng 4' });
  assert.equal(history.at(-1).text.length, 1500);
  assert.ok(history.every(item => !('tours' in item)), 'cards are never sent back');
});

test('fallback search link carries the question', () => {
  assert.equal(assistant.searchHref('Đi Đà Lạt tháng 12'), '/tour?q=%C4%90i+%C4%90%C3%A0+L%E1%BA%A1t+th%C3%A1ng+12');
  assert.equal(assistant.searchHref('  '), '/tour');
});

test('length hint appears near the limit', () => {
  assert.equal(assistant.lengthHint('a'.repeat(100)), null);
  assert.equal(assistant.lengthHint('a'.repeat(450)), '450/500');
});

test('the three suggested questions', () => {
  assert.deepEqual([...assistant.ASSISTANT_SUGGESTIONS], [
    'Tour Tết 3 ngày từ Sài Gòn dưới 5 triệu', 'Chính sách hủy tour', 'Đi Đà Lạt tháng 12',
  ]);
});

test('assistant lines sent back name the tour cards they showed, within the length limit', () => {
  const card = (id, title) => ({ tour: { id, title }, nextDepartureDate: null, availableSeats: null });
  const reply = line(1, 'assistant', 'x'.repeat(2000), { tours: [card('7', 'Tour Đà Lạt'), card('9', 'Tour Huế')] });
  const [item] = plain(assistant.buildHistory([reply]));
  assert.equal(item.text.length, 1500);
  assert.ok(item.text.endsWith('Thẻ tour đã hiển thị: Tour Đà Lạt (mã số 7); Tour Huế (mã số 9)'));
  assert.equal(plain(assistant.buildHistory([line(2, 'assistant', 'Chào bạn')]))[0].text, 'Chào bạn');
});

test('replies split into paragraphs, bullet lists and numbered steps', () => {
  assert.deepEqual(plain(assistant.replyBlocks('Gợi ý:\n• Áo ấm\n- Ô dù\n\n1. Đặt tour\n2) Thanh toán\nHết.')), [
    { kind: 'paragraph', text: 'Gợi ý:' },
    { kind: 'bullets', items: ['Áo ấm', 'Ô dù'] },
    { kind: 'steps', items: ['Đặt tour', 'Thanh toán'] },
    { kind: 'paragraph', text: 'Hết.' },
  ]);
  assert.deepEqual(plain(assistant.replyBlocks('<b>x</b>')), [{ kind: 'paragraph', text: '<b>x</b>' }]);
});

test('day strips follow the Vietnam calendar day', () => {
  const now = new Date('2026-12-06T10:00:00Z');
  assert.equal(assistant.dayLabel('2026-12-05T18:00:00Z', now), 'Hôm nay', '01:00 on 6/12 in Vietnam');
  assert.equal(assistant.dayLabel('2026-12-05T03:00:00Z', now), 'Hôm qua');
  assert.equal(assistant.dayLabel('2026-12-01T03:00:00Z', now), '01/12/2026');
  const lines = ['2026-12-05T16:30:00Z', '2026-12-05T17:30:00Z', '2026-12-05T18:00:00Z'].map(sentAt => ({ sentAt }));
  assert.deepEqual([0, 1, 2].map(i => assistant.startsNewDay(lines, i)), [true, true, false]);
});

test('the hotline the assistant gives matches the site contact', () => {
  const { readFileSync } = require('node:fs');
  const contact = loadTs('src/data/site-contact.ts').SITE_CONTACT;
  const rules = readFileSync('../backend/src/TravelHub.Api/Features/Assistant/AssistantRules.cs', 'utf8');
  assert.ok(rules.includes(`Hotline = "${contact.hotline}"`));
  assert.ok(rules.includes(`HotlineHours = "${contact.hoursShort}"`));
});
