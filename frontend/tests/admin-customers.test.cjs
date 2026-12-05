/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs, plain } = require('./load-ts.cjs');

const customers = loadTs('src/lib/admin/customers.ts');
const nav = loadTs('src/lib/admin/nav.ts');

test('a lock needs a 5–500 character reason; an unlock may go without one (same rule as the server)', () => {
  assert.match(customers.lockReasonProblem('', true), /5 đến 500/);
  assert.match(customers.lockReasonProblem(' spam ', true), /5 đến 500/);
  assert.equal(customers.lockReasonProblem('Gian lận thanh toán', true), null);
  assert.equal(customers.lockReasonProblem('   ', false), null);
  assert.match(customers.lockReasonProblem('ok', false), /5 đến 500/);
  assert.match(customers.lockReasonProblem('x'.repeat(501), true), /5 đến 500/);
});

test('only active accounts lock and only locked ones unlock; unverified accounts get no action', () => {
  assert.equal(customers.lockAction('active'), 'lock');
  assert.equal(customers.lockAction('disabled'), 'unlock');
  assert.equal(customers.lockAction('pending'), null);
});

test('links, paging and the breadcrumb of the customer pages', () => {
  assert.equal(customers.customerHref('42'), '/admin/customers/42');
  assert.equal(customers.customerPageCount(41), 3);
  assert.deepEqual(plain(nav.adminBreadcrumb('/admin/customers/42')).map(c => c.label),
    ['Quản trị', 'Khách hàng', 'Hồ sơ khách hàng']);
  assert.equal(nav.activeAdminHref('/admin/customers/42'), '/admin/customers');
});
