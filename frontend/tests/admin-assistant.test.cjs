/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs, plain } = require('./load-ts.cjs');

const helpers = loadTs('src/lib/admin/assistant.ts', { '@/lib/assistant': { MAX_HISTORY_ITEMS: 6 } });
const decode = loadTs('src/lib/decode.ts', { '@/lib/api-client': { ApiError: Error } });
const service = loadTs('src/services/admin-assistant.ts', {
  '@/lib/api-client': { apiPost: async () => ({}) }, '@/lib/decode': decode, '@/lib/admin/assistant': helpers,
});

test('suggested questions follow the role; only the admin is offered the audit review', () => {
  const staff = [...helpers.suggestionsFor('STAFF')];
  const manager = [...helpers.suggestionsFor('BRANCH_MANAGER')];
  const admin = [...helpers.suggestionsFor('ADMIN')];
  assert.ok(staff.length >= 2 && manager.length >= 3);
  assert.ok(admin.some(q => q.includes('Nhật ký')));
  assert.ok(![...staff, ...manager].some(q => q.includes('Nhật ký')));
  assert.deepEqual([...helpers.suggestionsFor('UNKNOWN')], staff);
});

test('a reply keeps admin cards only and drops links that leave the admin pages', () => {
  const reply = plain(service.decodeAdminReply({ reply: 'Có 1 đơn', usedAi: false, cards: [
    { kind: 'booking', title: 'Đơn SH1', url: '/admin/don-hang/SH1' },
    { kind: 'booking', title: 'Lừa', url: 'https://evil.example/admin/' },
    { kind: 'booking', title: 'Lừa 2', url: '//evil.example/admin/x' },
    { kind: 'unknown', title: 'Lạ', url: '/admin/x' },
  ] }));
  assert.deepEqual(reply, { reply: 'Có 1 đơn', usedAi: false,
    cards: [{ kind: 'booking', title: 'Đơn SH1', url: '/admin/don-hang/SH1' }] });
  assert.throws(() => service.decodeAdminReply({ cards: [], usedAi: true }));
});

test('history sends the last six lines without cards and clips long answers', () => {
  const lines = Array.from({ length: 8 }, (_, i) => ({ id: i, role: i % 2 ? 'assistant' : 'user',
    text: i === 7 ? 'x'.repeat(2000) : 'Dòng ' + i, cards: [{ kind: 'booking', title: 't', url: '/admin/a' }],
    usedAi: true }));
  const history = plain(helpers.adminHistory(lines));
  assert.equal(history.length, 6);
  assert.deepEqual(history[0], { role: 'user', text: 'Dòng 2' });
  assert.equal(history.at(-1).text.length, 1500);
  assert.ok(history.every(item => Object.keys(item).length === 2));
});

test('the briefing keeps the server order, labels priorities and drops tasks with a foreign link', () => {
  const task = (priority, title, url) => ({ priority, title, reason: 'Lý do', card: { kind: 'booking', title, url } });
  const briefing = plain(service.decodeBriefing({ summary: 'Có 2 việc', usedAi: false, tasks: [
    task('high', 'Gấp', '/admin/bookings/1'), task('low', 'Nhắc', '/admin/departures/2/manifest'),
    task('high', 'Lừa', 'https://evil.example/'), task('urgent', 'Lạ', '/admin/bookings/3'),
  ] }));
  assert.deepEqual(briefing.tasks.map(t => t.title), ['Gấp', 'Nhắc']);
  assert.equal(briefing.summary, 'Có 2 việc');
  assert.equal(helpers.PRIORITY_LABELS.high, 'Gấp');
  assert.equal(helpers.PRIORITY_LABELS.low, 'Nhắc việc');
});

test('a draft decodes with its source, and each target has its own route and wording', () => {
  assert.deepEqual(plain(service.decodeDraft({ draft: 'Chào anh/chị', usedAi: false })),
    { draft: 'Chào anh/chị', usedAi: false });
  assert.throws(() => service.decodeDraft({ usedAi: true }));
  assert.equal(service.draftPath('service-request', '5'), '/api/admin/assistant/drafts/service-requests/5');
  assert.equal(service.draftPath('booking', '7'), '/api/admin/assistant/drafts/bookings/7');
  assert.equal(helpers.DRAFT_LABEL, 'Bản nháp do AI soạn – kiểm tra trước khi gửi');
  assert.match(helpers.DRAFT_TARGETS['service-request'].button, /Soạn nháp bằng AI/);
  assert.match(helpers.DRAFT_TARGETS.booking.button, /Soạn nháp bằng AI/);
});

test('the review keeps known severities, safe links and its evidence lines', () => {
  const finding = (severity, url) => ({ severity, kind: 'mass_cancel', title: 'Hủy nhiều đơn: NV 7',
    explanation: '5 lần hủy; cần xem xét.', evidence: [{ at: '10:00 05/12/2026', actor: 'NV 7', text: 'Hủy đơn SH1' }],
    card: { kind: 'audit', title: 'Nhật ký', url } });
  const review = plain(service.decodeReview({ from: '2026-11-07', to: '2026-12-06', summary: 'Có 1 điểm',
    usedAi: false, findings: [finding('high', '/admin/audit-logs'), finding('high', 'javascript:alert(1)'),
      finding('critical', '/admin/audit-logs')] }));
  assert.equal(review.findings.length, 1);
  assert.equal(review.findings[0].evidence[0].text, 'Hủy đơn SH1');
  assert.equal(review.from, '2026-11-07');
  assert.deepEqual([...helpers.REVIEW_DAYS], [7, 30, 90]);
});

test('only admins see the Rà soát menu item', () => {
  const nav = loadTs('src/lib/admin/nav.ts');
  const caps = manageStaff => ({ manageCatalog: true, viewAudit: true, manageStaff, viewNationwide: true,
    manageNationwide: true });
  const hrefs = c => nav.visibleNav(c).flatMap(g => g.items.map(i => i.href));
  assert.ok(hrefs(caps(true)).includes('/admin/ra-soat'));
  assert.ok(!hrefs(caps(false)).includes('/admin/ra-soat'));
});

const askWith = apiPost => loadTs('src/services/admin-assistant.ts', {
  '@/lib/api-client': { apiPost }, '@/lib/decode': decode, '@/lib/admin/assistant': helpers,
});

test('an API error reaches the panel as that error, not as a crash', async () => {
  const failure = new Error('Bạn thao tác quá nhanh. Vui lòng chờ một phút rồi thử lại.');
  const ask = askWith(async () => { throw failure; });
  await assert.rejects(ask.askAdminAssistant('Đơn chờ?', []), failure);
});

test('a reply missing fields is refused with the format message instead of rendering half a bubble', async () => {
  for (const data of [{ reply: 'Có 1 đơn', usedAi: true }, { cards: [], usedAi: true }, { reply: 'x', cards: [] },
    { reply: 'x', cards: null, usedAi: false }]) {
    const ask = askWith(async () => ({ data }));
    await assert.rejects(ask.askAdminAssistant('Đơn chờ?', []), /trợ lý vận hành.*chưa đúng định dạng/);
  }
  await assert.rejects(askWith(async () => null).askAdminAssistant('Đơn chờ?', []), /chưa đúng định dạng/);
});

test('a render error inside the panel shows a message in the panel', () => {
  const jsx = (type, props) => ({ type, props });
  const { AssistantErrorBoundary } = loadTs('src/components/admin/assistant/AssistantErrorBoundary.tsx', {
    react: { Component: class { constructor(props) { this.props = props; } } },
    'react/jsx-runtime': { jsx, jsxs: jsx }, '@/components/ui/Icon': { Icon: 'Icon' },
    '@/lib/admin/assistant': helpers,
  });
  const boundary = new AssistantErrorBoundary({ children: 'panel', onClose: () => {} });
  assert.equal(boundary.render(), 'panel');
  boundary.state = AssistantErrorBoundary.getDerivedStateFromError(new TypeError('i is not a function'));
  assert.match(JSON.stringify(boundary.render()), /Trợ lý tạm thời không trả lời được/);
});

test('no effect returns the value of a scroll call (Chrome returns a Promise, React calls it as cleanup)', () => {
  const { execSync } = require('node:child_process');
  const hits = execSync('grep -rnE "use(Layout)?Effect\\(\\(\\) => [^{(]*scroll" src || true', { encoding: 'utf8' });
  assert.equal(hits.trim(), '');
});
