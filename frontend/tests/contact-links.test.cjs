/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs, plain } = require('./load-ts.cjs');

const lib = loadTs('src/lib/contact-links.ts');
const config = patch => ({
  hotline: '0123 456 789', hoursShort: '08:00–22:00', contactHref: '/tro-giup#lien-he',
  messengerHref: '/tro-giup#lien-he', zaloUrl: 'https://zalo.me/0123456789', ...patch,
});
const keys = buttons => plain(buttons).map(button => button.key);

test('hotline, Messenger and Zalo show left to right when every link is set', () => {
  assert.deepEqual(keys(lib.contactButtons(config({}))), ['hotline', 'messenger', 'zalo']);
});

test('an empty link hides its button', () => {
  assert.deepEqual(keys(lib.contactButtons(config({ zaloUrl: '' }))), ['hotline', 'messenger']);
  assert.deepEqual(keys(lib.contactButtons(config({ zaloUrl: '  ', messengerHref: '' }))), ['hotline']);
});

test('only links to another site open in a new tab', () => {
  const byKey = Object.fromEntries(plain(lib.contactButtons(config({}))).map(button => [button.key, button]));
  assert.equal(byKey.zalo.external, true);
  assert.equal(byKey.messenger.external, false);
  assert.equal(byKey.zalo.tooltip, 'Chat Zalo');
  assert.match(byKey.zalo.label, /Zalo/);
});

test('the Zalo QR popover is for screens from 768px', () => {
  assert.equal(lib.ZALO_POPOVER_MEDIA, '(min-width: 768px)');
});

test('NEXT_PUBLIC_ZALO_URL is used only when it is a zalo.me chat link', () => {
  const contact = loadTs('src/data/site-contact.ts');
  assert.equal(contact.zaloChatUrl(' https://zalo.me/0912345678 '), 'https://zalo.me/0912345678');
  assert.equal(contact.zaloChatUrl('https://zalo.me/1234567890123456789'), 'https://zalo.me/1234567890123456789');
  for (const bad of [undefined, '', 'zalo.me/0912345678', 'http://zalo.me/0912345678', 'https://evil.example/x',
    'https://zalo.me/091 234', 'javascript:alert(1)'])
    assert.equal(contact.zaloChatUrl(bad), contact.DEMO_ZALO_URL, String(bad));
  assert.equal(contact.SITE_CONTACT.zaloUrl, contact.DEMO_ZALO_URL, 'no process in the test sandbox: demo link');
});
