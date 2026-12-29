/* eslint-disable @typescript-eslint/no-require-imports -- CommonJS harness for TypeScript modules. */
const { test } = require('node:test');
const assert = require('node:assert/strict');
const { loadTs, plain } = require('./load-ts.cjs');

const messages = loadTs('src/lib/service-request-messages.ts');
const decode = loadTs('src/lib/decode.ts', { '@/lib/api-client': { ApiError: Error } });
const service = loadTs('src/services/admin-service-requests.ts', {
  '@/lib/api-client': { apiGet: async () => ({}), apiPost: async () => ({}) },
  '@/lib/decode': decode,
  '@/lib/admin/service-requests': { apiQuery: () => '' },
});

const staffMessage = { id: '1', sender: 'staff', authorName: 'Lan', body: 'Chào', emailStatus: 'failed',
  createdAt: '2026-12-29T03:00:00Z' };

test('a message must have text and at most 2000 characters', () => {
  assert.equal(messages.messageError('   '), 'Vui lòng nhập nội dung tin nhắn.');
  assert.equal(messages.messageError(' ' + 'a'.repeat(2000) + ' '), null);
  assert.equal(messages.messageError('a'.repeat(2001)), 'Tin nhắn tối đa 2000 ký tự.');
});

test('staff see names and email status, customers see SàiHành and themselves', () => {
  assert.equal(messages.senderLabel(staffMessage, 'staff'), 'Lan (nhân viên)');
  assert.equal(messages.senderLabel(staffMessage, 'customer'), 'SàiHành');
  assert.equal(messages.senderLabel({ ...staffMessage, sender: 'customer' }, 'staff'), 'Khách');
  assert.equal(messages.senderLabel({ ...staffMessage, sender: 'customer' }, 'customer'), 'Bạn');
  assert.equal(messages.emailNote('failed'), 'Chưa gửi được email');
  assert.equal(messages.emailNote(null), null);
});

test('admin detail carries the conversation and the unread count', () => {
  const detail = plain(service.decodeDetail({
    summary: { id: '5', code: 'YC1', serviceType: 'visa', fullName: 'A', phone: '0901', email: null,
      status: 'contacted', assignedUserId: null, assignedToName: null, createdAt: 'x', updatedAt: 'y',
      unreadCustomerMessages: 2, hasAccount: false },
    customerNote: null, details: {}, consentAt: 'z', notes: [],
    messages: [{ ...staffMessage, body: '<b>giá</b>', readAt: null }],
  }));
  assert.equal(detail.summary.unreadCustomerMessages, 2);
  assert.equal(detail.summary.hasAccount, false);
  assert.deepEqual(detail.messages, [{ ...staffMessage, body: '<b>giá</b>' }]);
});

test('message bodies render as text, and the customer pages never touch internal notes', () => {
  const { readFileSync } = require('node:fs');
  const thread = readFileSync('src/components/service-requests/MessageThread.tsx', 'utf8');
  assert.match(thread, /<p>\{message\.body\}<\/p>/);
  assert.doesNotMatch(thread, /dangerouslySetInnerHTML/);
  for (const file of ['MyRequestPage.tsx', 'MyRequestsPage.tsx']) {
    assert.doesNotMatch(readFileSync(`src/components/service-requests/${file}`, 'utf8'), /notes|ghi chú nội bộ/i);
  }
  assert.doesNotMatch(readFileSync('src/services/my-service-requests.ts', 'utf8'), /notes/);
});

test('the AI draft only fills the reply box: sending stays a separate button', () => {
  const { readFileSync } = require('node:fs');
  const replies = readFileSync('src/components/admin/ServiceRequestReplies.tsx', 'utf8');
  assert.match(replies, /onClick=\{\(\) => void draft\.generate\(\)\}/);
  assert.match(replies, /value=\{draft\.text\}/);
  assert.match(replies, /submitLabel="Gửi trả lời"/);
});

test('the reply hint says where a guest reads the reply', () => {
  assert.match(messages.replyHint(false), /^Khách gửi khi chưa đăng nhập: chỉ nhận qua email/);
  assert.match(messages.replyHint(true), /Yêu cầu của tôi/);
});
