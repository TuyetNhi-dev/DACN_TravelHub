/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs } = require('./load-ts.cjs');

const lib = loadTs('src/lib/public-demo.ts');

test('the Cloudflare quick tunnel address is the public demo', () => {
  assert.equal(lib.isPublicDemoHost('internship-specific-tenant-achievements.trycloudflare.com'), true);
  assert.equal(lib.isPublicDemoHost('ABC.TryCloudflare.com'), true);
});

test('the local machine and look-alike hosts are not', () => {
  const hosts = ['localhost', '127.0.0.1', '192.168.1.74', 'trycloudflare.com.evil.example', 'xtrycloudflare.com'];
  for (const host of hosts) {
    assert.equal(lib.isPublicDemoHost(host), false, host);
  }
});
