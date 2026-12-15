/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { readFileSync } = require('node:fs');
const { loadTs } = require('./load-ts.cjs');

const labels = loadTs('src/lib/admin/labels.ts');
const SERVER_ACTIONS = '../backend/src/TravelHub.Api/Features/Admin/Audit/AuditEntry.cs';

test('every audit action the server writes has a Vietnamese label in the log filter', () => {
  const source = readFileSync(SERVER_ACTIONS, 'utf8');
  const start = source.indexOf('class AuditActions');
  const block = source.slice(start, source.indexOf('IReadOnlySet<string> All', start));
  const server = [...block.matchAll(/const string \w+ = "([a-z_.]+)";/g)].map(match => match[1]);
  const labelled = new Set([...labels.AUDIT_ACTIONS].map(item => item.value));
  assert.ok(server.includes('departure.manifest_view') && server.includes('departure.manifest_export'));
  assert.deepEqual(server.filter(action => !labelled.has(action)), []);
});
