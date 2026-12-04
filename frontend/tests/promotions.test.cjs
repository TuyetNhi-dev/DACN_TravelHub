/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs, plain } = require('./load-ts.cjs');

const promotions = loadTs('src/lib/promotions.ts');
const forms = loadTs('src/lib/admin/forms.ts');
const format = loadTs('src/lib/format.ts');
const admin = loadTs('src/lib/admin/promotions.ts', { '@/lib/admin/forms': forms, '@/lib/format': format });

test('a refused code is never applied; an applied one is sent only for the amount it was checked against', () => {
  assert.equal(promotions.appliedFrom({ code: 'TET', discount: 0, message: 'Mã đã hết hạn.' }, 2000000), null);
  const applied = promotions.appliedFrom({ code: 'TET', discount: 200000, message: null }, 2000000);
  assert.deepEqual(plain(applied), { code: 'TET', discount: 200000, amount: 2000000 });
  assert.equal(promotions.codeToSend(applied, 2000000), 'TET');
  assert.equal(promotions.codeToSend(applied, 3000000), null);
  assert.equal(promotions.codeToSend(null, 2000000), null);
  assert.equal(promotions.normalizePromotionCode('  tet2027 '), 'TET2027');
});

const promo = {
  id: '1', code: 'TET2027', title: 'Tết', discountType: 'percent', discountValue: 10, minOrderTotal: 1000000,
  maxDiscountAmount: 200000, startDate: '2027-01-01', endDate: '2027-02-28', quota: 100, usedCount: 12,
  perCustomerLimit: 1, status: 'active', serviceTypes: ['tour', 'hotel'], tourCodes: ['SEA001'], canEdit: true,
};

test('admin form round-trips a code; blank limits become null and a fixed discount drops the cap', () => {
  const form = admin.promotionFormFrom(promo);
  assert.equal(form.tourCodes, 'SEA001');
  const input = plain(admin.toSavePromotionInput({ ...form, quota: '', tourCodes: 'sea001, sh-mb-001  ' }));
  assert.equal(input.quota, null);
  assert.deepEqual(input.tourCodes, ['SEA001', 'SH-MB-001']);
  assert.equal(input.maxDiscountAmount, 200000);
  const fixed = plain(admin.toSavePromotionInput({ ...form, discountType: 'fixed', discountValue: '300.000' }));
  assert.equal(fixed.discountValue, 300000);
  assert.equal(fixed.maxDiscountAmount, null);
});

test('the list describes the discount and the usage', () => {
  assert.match(admin.describeDiscount(promo), /Giảm 10% \(tối đa 200\.000/);
  assert.match(admin.describeDiscount(promo), /đơn từ 1\.000\.000/);
  assert.equal(admin.usageText(promo), '12/100 lượt');
  assert.equal(admin.usageText({ ...promo, quota: null }), '12 lượt (không giới hạn)');
  assert.equal(admin.promotionPageCount(41), 3);
});
