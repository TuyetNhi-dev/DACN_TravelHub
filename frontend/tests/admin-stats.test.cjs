/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs, plain } = require('./load-ts.cjs');

const dashboard = loadTs('src/lib/admin/dashboard.ts');
const stats = loadTs('src/lib/admin/stats.ts', { '@/lib/admin/dashboard': dashboard });
const decode = loadTs('src/lib/decode.ts', { '@/lib/api-client': { ApiError: Error } });
const adminDecode = loadTs('src/lib/admin/decode.ts', {
  '@/lib/decode': decode, '@/lib/tours/sellable': loadTs('src/lib/tours/sellable.ts'),
});
const statsDecode = loadTs('src/lib/admin/stats-decode.ts', { '@/lib/decode': decode,
  '@/lib/admin/decode': adminDecode });
const nav = loadTs('src/lib/admin/nav.ts');

const figure = (value, previous, changePercent) => ({ value, previous, changePercent });

test('presets end today and cover exactly N days; the default is the last 30 days of every service', () => {
  assert.deepEqual(plain(stats.presetRange(7, '2026-12-13')), { from: '2026-12-07', to: '2026-12-13' });
  assert.deepEqual(plain(stats.presetRange(30, '2026-03-01')), { from: '2026-01-31', to: '2026-03-01' });
  assert.deepEqual(plain(stats.defaultStatsFilter('2026-12-13')),
    { from: '2026-11-14', to: '2026-12-13', serviceType: '' });
  assert.equal(stats.rangeDays({ from: '2026-12-01', to: '2026-12-01' }), 1);
});

test('a range is refused when a date is missing, reversed or longer than the API allows', () => {
  assert.equal(stats.rangeError({ from: '2026-12-01', to: '2026-12-13' }), null);
  assert.match(stats.rangeError({ from: '', to: '2026-12-13' }), /đủ ngày/);
  assert.match(stats.rangeError({ from: '2026-12-14', to: '2026-12-13' }), /trước hoặc bằng/);
  assert.equal(stats.rangeError({ from: '2025-11-09', to: '2026-12-13' }), null); // 400 days
  assert.match(stats.rangeError({ from: '2025-11-08', to: '2026-12-13' }), /tối đa 400/);
});

test('change wording uses Vietnamese numbers, and a higher cancel rate reads as bad', () => {
  assert.deepEqual(plain(stats.changeText(figure(110, 100, 12.5))),
    { text: 'Tăng 12,5% so với kỳ trước', tone: 'good' });
  assert.deepEqual(plain(stats.changeText(figure(-5, 10, -150))),
    { text: 'Giảm 150% so với kỳ trước', tone: 'bad' });
  assert.equal(stats.changeText(figure(12, 10, 20), false).tone, 'bad');
  assert.equal(stats.changeText(figure(8, 10, -20), false).tone, 'good');
  assert.equal(stats.changeText(figure(5, 0, null)).tone, 'none');
  assert.equal(stats.changeText(figure(5, 5, 0)).text, 'Bằng kỳ trước');
  assert.equal(stats.percentText(33.333), '33,3%');
  assert.equal(stats.percentText(null), '—');
});

test('buckets read as day/month, statuses and providers get Vietnamese labels', () => {
  assert.equal(stats.bucketLabel('2026-12-03', 'day'), '03/12');
  assert.equal(stats.bucketLabel('2026-02', 'month'), 'T2/2026');
  assert.equal(stats.statusLabel('cancelled'), 'Đã hủy');
  assert.equal(stats.providerLabel('vnpay'), 'VNPAY');
  assert.equal(stats.providerLabel('khac'), 'khac');
});

test('the value axis keeps 0 as a tick and reaches below 0 only for negative revenue', () => {
  const positive = plain(stats.valueScale([0, 1_200_000, 4_800_000]));
  assert.equal(positive.bottom, 0);
  assert.ok(positive.top >= 4_800_000 && positive.ticks.includes(0));
  const negative = plain(stats.valueScale([-1_500_000, 3_000_000]));
  assert.ok(negative.bottom <= -1_500_000 && negative.top >= 3_000_000);
  assert.ok(negative.ticks.includes(0));
  assert.deepEqual(plain(stats.valueScale([0, 0])), { top: 0, bottom: 0, ticks: [0] });
});

test('provider shares add up to the money collected and drop empty channels', () => {
  const shares = plain(stats.providerShares([{ key: 'simulated', amount: 3_000_000 },
    { key: 'vnpay', amount: 1_000_000 }, { key: 'sepay', amount: 0 }]));
  assert.deepEqual(shares.map(s => [s.label, s.percent]), [['Mô phỏng', 75], ['VNPAY', 25]]);
  assert.deepEqual(plain(stats.providerShares([])), []);
});

test('the decoder keeps negative revenue and null comparisons as sent', () => {
  const card = (value, previous, changePercent) => ({ value, previous, changePercent });
  const decoded = statsDecode.decodeAdminStats({
    from: '2026-11-14', to: '2026-12-13', previousFrom: '2026-10-15', previousTo: '2026-11-13', groupBy: 'day',
    serviceType: null,
    cards: { revenue: card(-500000, 0, null), orders: card(3, 2, 50), confirmed: card(1, 1, 0),
      cancelRate: card(33.3, 0, null), averageOrder: card(null, null, null) },
    revenue: [{ bucket: '2026-12-13', collected: 0, refunded: 500000, revenue: -500000 }],
    ordersByStatus: [{ key: 'cancelled', count: 1 }], paymentsByProvider: [], topTours: [], lowFillDepartures: [],
    refundQueue: { count: 0, amount: 0 },
    underMinimum: [{ departureId: '9', tourId: '2', tourCode: 'TOUR002', tourTitle: 'Sa Pa',
      departureDate: '2026-12-18', branchName: 'Chi nhánh Hà Nội (DEMO)', status: 'open', confirmedGuests: 3,
      minGuests: 10, capacity: 25 }],
  });
  assert.equal(decoded.cards.revenue.value, -500000);
  assert.equal(decoded.cards.revenue.changePercent, null);
  assert.equal(decoded.cards.averageOrder.value, null);
  assert.equal(decoded.revenue[0].revenue, -500000);
  assert.deepEqual([decoded.underMinimum[0].confirmedGuests, decoded.underMinimum[0].minGuests], [3, 10]);
  assert.throws(() => statsDecode.decodeAdminStats({ from: '2026-11-14' }));
});

test('the deposit balances still owed come with the figures, zero from an older API', () => {
  const base = { from: '2026-11-14', to: '2026-12-13', previousFrom: '2026-10-15', previousTo: '2026-11-13',
    groupBy: 'day', serviceType: null, cards: { revenue: figure(0, 0, null), orders: figure(0, 0, null),
      confirmed: figure(0, 0, null), cancelRate: figure(null, null, null), averageOrder: figure(null, null, null) },
    revenue: [], ordersByStatus: [], paymentsByProvider: [], topTours: [], lowFillDepartures: [],
    refundQueue: { count: 0, amount: 0 }, underMinimum: [] };
  assert.deepEqual(plain(statsDecode.decodeAdminStats({ ...base, outstanding: { orders: 2, amount: 9000000 } })
    .outstanding), { orders: 2, amount: 9000000 });
  assert.deepEqual(plain(statsDecode.decodeAdminStats(base).outstanding), { orders: 0, amount: 0 });
});

test('the menu shows Thống kê to managers and admins only', () => {
  const caps = manageCatalog => ({ manageCatalog, viewAudit: false, manageStaff: false, viewNationwide: false,
    manageNationwide: false });
  const hrefs = c => nav.visibleNav(c).flatMap(group => group.items.map(item => item.href));
  assert.ok(hrefs(caps(true)).includes('/admin/thong-ke'));
  assert.ok(!hrefs(caps(false)).includes('/admin/thong-ke'));
  assert.deepEqual(plain(nav.adminBreadcrumb('/admin/thong-ke')),
    [{ label: 'Quản trị', href: '/admin' }, { label: 'Thống kê' }]);
});

test('the under-minimum to-do jumps to its dashboard panel; an older dashboard API decodes as an empty list', () => {
  const todo = { overduePendingItems: 0, newServiceRequests: 0, departuresBelowMinimum: 2, pendingRefunds: 0 };
  assert.deepEqual(plain(dashboard.todoItems(todo)).map(item => [item.label, item.count, item.href]),
    [['Lịch 7 ngày tới chưa đủ khách đã xác nhận', 2, '/admin#lich-chua-du-khach']]);
  const old = adminDecode.decodeDashboard({ ordersToday: 0, revenueThisMonth: 0, pendingItems: 0, upcoming: [],
    revenueByRegion: [] });
  assert.deepEqual(plain(old.underMinimum), []);
});
