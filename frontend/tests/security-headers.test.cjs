/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs } = require('./load-ts.cjs');

const config = loadTs('next.config.ts', {}, { process: { env: {} } });
const byName = Object.fromEntries(config.SECURITY_HEADERS.map(h => [h.key, h.value]));

test('pages get the safe headers only, no full CSP', () => {
  assert.equal(byName['Content-Security-Policy'], "frame-ancestors 'none'");
  assert.equal(byName['X-Frame-Options'], 'DENY');
  assert.equal(byName['X-Content-Type-Options'], 'nosniff');
  assert.equal(byName['Referrer-Policy'], 'strict-origin-when-cross-origin');
  assert.equal(byName['Permissions-Policy'], 'camera=(self), microphone=(), geolocation=()');
});

test('the rule covers pages but skips /api, which the backend already stamps', () => {
  const pattern = new RegExp('^/' + config.SECURITY_HEADER_SOURCE.match(/\((.*)\)$/)[1] + '$');
  for (const path of ['/', '/tour/92', '/payment/result', '/admin/check-in', '/vendor/maplibre-gl-worker.mjs'])
    assert.ok(pattern.test(path), path);
  assert.equal(pattern.test('/api/tours/92'), false);
});

test('next.config registers the rule', async () => {
  const rules = await config.default.headers();
  assert.equal(rules.length, 1);
  assert.equal(rules[0].source, config.SECURITY_HEADER_SOURCE);
});
