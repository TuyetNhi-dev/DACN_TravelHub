/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs, plain } = require('./load-ts.cjs');

const format = loadTs('src/lib/format.ts', {}, { Intl, Date });
const calendar = loadTs('src/lib/flights/calendar.ts');
const region = loadTs('src/lib/tours/departure-region.ts');
const budget = loadTs('src/lib/tours/budget.ts', {
  '@/lib/flights/calendar': calendar, '@/lib/format': format, '@/lib/tours/departure-region': region,
});

const form = patch => ({ ...budget.INITIAL_BUDGET_FORM, ...patch });

test('the amount keeps digits only and shows grouped like 10.000.000', () => {
  assert.equal(budget.budgetDigits('10.000.000 đ'), '10000000');
  assert.equal(budget.budgetDigits('0050000'), '50000');
  assert.equal(budget.budgetDigits('12345678901234'), '123456789', 'capped at 9 digits');
  assert.equal(budget.formatBudgetInput('10000000'), '10.000.000');
  assert.equal(budget.formatBudgetInput('500000'), '500.000');
  assert.equal(budget.formatBudgetInput(''), '');
});

test('budget limits mirror the server (500.000 – 500.000.000)', () => {
  assert.equal(budget.budgetError('500000'), null);
  assert.equal(budget.budgetError('500000000'), null);
  assert.match(budget.budgetError('499999'), /^Ngân sách từ/);
  assert.match(budget.budgetError(''), /^Ngân sách từ/);
});

test('quick buttons are 5tr, 10tr and 20tr', () => {
  assert.deepEqual(plain(budget.QUICK_BUDGETS).map(item => [item.label, item.amount]),
    [['5tr', 5_000_000], ['10tr', 10_000_000], ['20tr', 20_000_000]]);
});

test('only set filters become parameters', () => {
  assert.equal(String(budget.budgetParams(form({ children: 1 }))), 'budget=10000000&adults=2&children=1&infants=0');
  assert.equal(String(budget.budgetParams(form({ region: 'hcm', month: '2027-01' }))),
    'budget=10000000&adults=2&children=0&infants=0&departure=hcm&month=2027-01');
});

test('month options start with the current month and cross the year', () => {
  const options = plain(budget.monthOptions('2026-12-06', 3));
  assert.deepEqual(options, [
    { value: '2026-12', label: 'Tháng 12/2026' },
    { value: '2027-01', label: 'Tháng 1/2027' },
    { value: '2027-02', label: 'Tháng 2/2027' },
  ]);
});

test('difference reads as money left or over', () => {
  assert.match(budget.differenceLabel({ difference: 500000 }), /^Còn dư 500\.000/);
  assert.match(budget.differenceLabel({ difference: -450000 }), /^Vượt 450\.000/);
  assert.match(budget.differenceLabel({ difference: 0 }), /^Còn dư 0/);
});

test('empty results suggest a bigger budget and dropping the filters that are set', () => {
  assert.equal(budget.emptyHints(form({})).length, 1);
  const hints = plain(budget.emptyHints(form({ month: '2027-01', region: 'north' })));
  assert.match(hints[0], /^Tăng ngân sách, ví dụ lên 13\.000\.000/);
  assert.equal(hints.length, 3);
});

test('departure date shows the year only outside the current one', () => {
  assert.equal(budget.departureLabel('2026-12-26', '2026-12-06'), '26/12');
  assert.equal(budget.departureLabel('2027-01-10', '2026-12-06'), '10/01/2027');
});

test('the page URL round-trips the form, and impossible values fall back', () => {
  const read = query => plain(budget.budgetFormFromParams(key => new URLSearchParams(query).get(key), '2026-12-07'));
  const full = form({ budget: '8000000', adults: 3, children: 1, infants: 2, region: 'north', month: '2027-01' });
  assert.deepEqual(read(String(budget.budgetParams(full))), full);
  assert.deepEqual(read(''), plain(budget.INITIAL_BUDGET_FORM));
  const fixed = read('budget=abc&adults=0&children=-1&infants=9&departure=mars&month=2020-01');
  assert.deepEqual(fixed, plain(budget.INITIAL_BUDGET_FORM));
  assert.equal(read('budget=300000').budget, '300000', 'a too small amount is kept so its error shows');
  assert.equal(read('adults=2&infants=3').infants, 0, 'at most one infant per adult');
});
