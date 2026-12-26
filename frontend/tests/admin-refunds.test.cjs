/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs, plain } = require('./load-ts.cjs');

const forms = loadTs('src/lib/admin/forms.ts');
const format = loadTs('src/lib/format.ts');
const refunds = loadTs('src/lib/admin/refunds.ts', { '@/lib/admin/forms': forms, '@/lib/format': format });
const departures = loadTs('src/lib/admin/departures.ts', { '@/lib/admin/forms': forms,
  '@/lib/tours/sellable': loadTs('src/lib/tours/sellable.ts'), '@/lib/format': format });
const dashboard = loadTs('src/lib/admin/dashboard.ts');

test('"Đã hoàn" needs the VNPAY refund code, "Hoàn thất bại" the reason', () => {
  assert.equal(refunds.refundIssue('succeeded', ' VNP-889 '), null);
  assert.match(refunds.refundIssue('succeeded', '   '), /mã giao dịch hoàn/);
  assert.match(refunds.refundIssue('succeeded', 'A'.repeat(refunds.MAX_REFUND_CODE_LENGTH + 1)), /tối đa 160/);
  assert.equal(refunds.refundIssue('failed', 'Thẻ đã đóng'), null);
  assert.match(refunds.refundIssue('failed', ''), /lý do/);
});

test('every refund status has a label; an unknown one is shown as is', () => {
  assert.equal(refunds.refundStatusMeta('pending').label, 'Cần hoàn qua VNPAY');
  assert.equal(refunds.refundStatusMeta('failed').tone, 'danger');
  assert.equal(refunds.refundStatusMeta('weird').label, 'weird');
});

const paidTour = (overrides = {}) => ({
  id: '9', serviceType: 'tour', itemStatus: 'confirmed', startDate: '2026-12-20', total: 1000000,
  cancellationQuote: {
    daysBeforeDeparture: 16, feePercent: 30, fee: 300000, refundAmount: 700000, nonRefundable: false,
  },
  ...overrides,
});
const caps = {
  manageCatalog: true, viewAudit: true, manageStaff: false, viewNationwide: false, manageNationwide: false,
};

test('staff cancel a paid order before its service starts; hotels and flights need a nationwide manager', () => {
  assert.equal(refunds.canCancelPaid(paidTour(), '2026-12-04', caps), true);
  assert.equal(refunds.canCancelPaid(paidTour({ startDate: '2026-12-04' }), '2026-12-04', caps), false);
  assert.equal(refunds.canCancelPaid(paidTour({ itemStatus: 'pending' }), '2026-12-04', caps), false);
  assert.equal(refunds.canCancelPaid(paidTour({ serviceType: 'hotel' }), '2026-12-04', caps), false);
  assert.equal(refunds.canCancelPaid(paidTour({ serviceType: 'hotel' }), '2026-12-04',
    { ...caps, manageNationwide: true }), true);
});

test('a tour refunds at least the fee table, a partner service anything up to what was paid; reason required', () => {
  const tour = refunds.paidCancelBounds(paidTour());
  assert.deepEqual(plain(tour), { min: 700000, max: 1000000 });
  assert.equal(refunds.paidCancelProblem('700.000', 'Khách đổi lịch', tour), null);
  assert.equal(refunds.paidCancelProblem('1000000', 'Miễn phí cho khách', tour), null);
  assert.match(refunds.paidCancelProblem('699999', 'Khách đổi lịch', tour), /ít nhất/);
  assert.match(refunds.paidCancelProblem('1000001', 'Khách đổi lịch', tour), /Không vượt quá/);
  assert.match(refunds.paidCancelProblem('', 'Khách đổi lịch', tour), /0 nếu không hoàn/);
  assert.match(refunds.paidCancelProblem('700000', 'ok', tour), /Lý do/);
  const hotel = refunds.paidCancelBounds(paidTour({ serviceType: 'hotel' }));
  assert.equal(hotel.min, 0);
  assert.equal(refunds.paidCancelProblem('0', 'Đối tác thu phí 100%', hotel), null);
  assert.equal(refunds.refundPageCount(21), 2);
});

test('cancelling a departure first says how many orders close and what the full refunds cost', () => {
  const departure = { activeBookings: 3, paidBookings: 2, paidTotal: 4500000 };
  const text = departures.departureCancelWarning(departure);
  assert.match(text, /3 đơn sẽ bị hủy/);
  assert.match(text, /2 đơn đã thanh toán được hoàn 100%/);
  assert.match(text, /4\.500\.000/);
  assert.match(text, /1 đơn chưa thanh toán/);
  assert.match(departures.departureCancelWarning({ activeBookings: 0, paidBookings: 0, paidTotal: 0 }),
    /chưa có đơn/);
});

test('pending refunds show on the dashboard to-do list and link to the queue', () => {
  const todo = { overduePendingItems: 0, newServiceRequests: 0, departuresBelowMinimum: 0, pendingRefunds: 2 };
  assert.deepEqual(plain(dashboard.todoItems(todo)).map(item => [item.count, item.href]), [[2, '/admin/refunds']]);
});

test('a refund shows who queued it, who closed it and what it creates again', () => {
  const base = { createdByName: null, resolvedByName: null, retryOfId: null };
  assert.equal(refunds.refundPeopleText(base), null);
  assert.equal(refunds.refundPeopleText({ ...base, createdByName: 'Quản trị', resolvedByName: 'Quản lý HN' }),
    'Tạo bởi Quản trị · Xử lý bởi Quản lý HN');
  assert.equal(refunds.refundPeopleText({ ...base, retryOfId: '12' }), 'Tạo lại từ khoản #12');
  assert.match(refunds.SECOND_APPROVER_NOTE, /khác người tạo/);
});

test('refund lines decode the control fields (migration 028)', () => {
  const decode = loadTs('src/lib/decode.ts', { '@/lib/api-client': { ApiError: Error } });
  const ops = loadTs('src/lib/admin/ops-decode.ts', { '@/lib/decode': decode });
  const activity = ops.decodeBookingActivity({ payments: [], history: [], notes: [], refunds: [{
    id: '5', amount: 100, status: 'failed', reason: null, createdAt: '2026-12-01T00:00:00Z', providerRefundId: null,
    createdByName: 'Quản trị', resolvedByName: 'Quản lý HN', retryOfId: null, needsSecondApprover: true,
    canRetry: true,
  }] });
  assert.deepEqual(plain(activity.refunds[0]), {
    id: '5', amount: 100, status: 'failed', reason: null, createdAt: '2026-12-01T00:00:00Z', providerRefundId: null,
    createdByName: 'Quản trị', resolvedByName: 'Quản lý HN', retryOfId: null, needsSecondApprover: true,
    canRetry: true,
  });
});
