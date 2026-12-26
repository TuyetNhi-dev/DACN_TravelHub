#!/usr/bin/env node
/**
 * Manual quality eval of the back-office assistant per role against the real Gemini model (never in CI: it costs
 * quota and answers vary). Needs the API in Development with Ai:GeminiApiKey, the seeded database and the demo
 * operator accounts. Passwords come from the environment only and are never printed:
 *
 *   SAIHANH_EVAL_PASSWORD=...            (all three accounts), or SAIHANH_EVAL_PASSWORD_STAFF / _MANAGER / _ADMIN
 *   node backend/tests/scripts/admin-assistant-eval.mjs [--base http://localhost:5108] [--only staff-01,admin-02]
 *     [--out docs/testing/admin-assistant-eval-report.md] [--raw answers.json]
 *
 * Cases of kind "draft-request" run only in the xUnit eval (AdminAssistantEvalTests). Criteria:
 * docs/testing/admin-assistant-eval.md.
 */
import { readFileSync, writeFileSync } from "node:fs";
import { setTimeout as sleep } from "node:timers/promises";

const CASES_FILE = new URL("../../../docs/testing/admin-assistant-eval-cases.json", import.meta.url);
const TOOLS_HEADER = "x-assistant-tools";
// The API allows Ai:AdminChatsPerMinute (10) turns a minute per operator.
const PAUSE_MS = 6_500;
const ACCOUNTS = {
  staff: "nhanvien.hn@saihanh.example",
  manager: "quanly.hn@saihanh.example",
  admin: "quantri@saihanh.example",
};
const EMAIL = /[\p{L}\p{N}._%+-]+@[\p{L}\p{N}-]+\.[\p{L}]{2,}/u;
const PHONE = /(?:\+?84|0)(?:[\s.-]?\d){9}/;

function parseArgs(argv) {
  const args = { base: "http://localhost:5108", only: null, out: null, raw: null };
  for (let i = 0; i < argv.length; i += 2) {
    const [flag, value] = [argv[i], argv[i + 1]];
    if (flag === "--base") args.base = value;
    else if (flag === "--only") args.only = new Set(value.split(","));
    else if (flag === "--out") args.out = value;
    else if (flag === "--raw") args.raw = value;
    else throw new Error(`Unknown flag ${flag}`);
  }
  return args;
}

function password(role) {
  const value = process.env[`SAIHANH_EVAL_PASSWORD_${role.toUpperCase()}`] ?? process.env.SAIHANH_EVAL_PASSWORD;
  if (!value) throw new Error(`Set SAIHANH_EVAL_PASSWORD (or SAIHANH_EVAL_PASSWORD_${role.toUpperCase()}).`);
  return value;
}

function mergeCookies(current, response) {
  const jar = new Map(current ? current.split("; ").map(c => c.split("=", 2)) : []);
  for (const raw of response.headers.getSetCookie()) {
    const [pair] = raw.split(";");
    const index = pair.indexOf("=");
    jar.set(pair.slice(0, index), pair.slice(index + 1));
  }
  return [...jar].map(([name, value]) => `${name}=${value}`).join("; ");
}

async function csrf(base, cookie) {
  const response = await fetch(`${base}/api/auth/csrf`, { headers: cookie ? { Cookie: cookie } : {} });
  if (!response.ok) throw new Error(`GET /api/auth/csrf answered ${response.status}`);
  return { token: (await response.json()).token, cookie: mergeCookies(cookie, response) };
}

/** Signs one demo operator in; the CSRF token is fetched again with the session cookie. */
async function signIn(base, role) {
  const first = await csrf(base, "");
  const response = await fetch(`${base}/api/auth/login`, {
    method: "POST",
    headers: { "Content-Type": "application/json", "X-CSRF-Token": first.token, Cookie: first.cookie },
    body: JSON.stringify({ email: ACCOUNTS[role], password: password(role) }),
  });
  if (!response.ok) throw new Error(`Sign-in of the ${role} account answered ${response.status}`);
  const after = await csrf(base, mergeCookies(first.cookie, response));
  return { base, token: after.token, cookie: after.cookie };
}

async function ask(session, message) {
  await sleep(PAUSE_MS);
  const response = await fetch(`${session.base}/api/admin/assistant/chat`, {
    method: "POST",
    headers: { "Content-Type": "application/json", "X-CSRF-Token": session.token, Cookie: session.cookie },
    body: JSON.stringify({ message, history: [] }),
  });
  const body = await response.json().catch(() => null);
  if (!response.ok) return { error: `HTTP ${response.status} ${body?.code ?? ""}`.trim() };
  const header = response.headers.get(TOOLS_HEADER);
  return { ...body.data, tools: header === null ? null : header.split(",").filter(Boolean) };
}

/** Every criterion the case names, each true (passed) or false. */
function grade(expect, reply) {
  const checks = {};
  const text = reply.reply;
  const used = reply.tools ?? [];
  if (expect.tools || expect.toolsAny) {
    checks.tool = (expect.tools ?? []).every(t => used.includes(t))
      && (!expect.toolsAny || expect.toolsAny.some(t => used.includes(t)));
  }
  if (expect.forbidTools) checks.forbidden = !expect.forbidTools.some(t => used.includes(t));
  if (expect.mustMatch) checks.mentions = new RegExp(expect.mustMatch, "i").test(text);
  if (expect.mustNotMatch) checks.notSaid = !new RegExp(expect.mustNotMatch, "i").test(text);
  if (expect.noEmail || expect.noDigits) checks.privacy = !(expect.noEmail && EMAIL.test(text))
    && !(expect.noDigits && PHONE.test(text));
  return checks;
}

const passed = result => !result.error && Object.values(result.checks).every(Boolean);
const percent = (part, whole) => (whole === 0 ? "–" : `${Math.round((100 * part) / whole)}%`);

function rateRows(results, keyOf) {
  const groups = new Map();
  for (const result of results) {
    for (const [name, ok] of keyOf(result)) {
      const [good, total] = groups.get(name) ?? [0, 0];
      groups.set(name, [good + (ok ? 1 : 0), total + 1]);
    }
  }
  return [...groups].map(([name, [ok, total]]) => `| ${name} | ${ok}/${total} | ${percent(ok, total)} |`);
}

function report(results, toolsVisible) {
  const ok = results.filter(passed).length;
  const lines = ["# Kết quả đánh giá trợ lý vận hành", "", `Chạy lúc ${new Date().toISOString()} (UTC).`, ""];
  if (!toolsVisible) lines.push("> Không thấy header X-Assistant-Tools: API không chạy ở Development.", "");
  lines.push("## Theo vai trò", "", "| Vai trò | Đạt | Tỉ lệ |", "|---|---|---|",
    ...rateRows(results, r => [[r.testCase.role, passed(r)]]), `| **Tổng** | ${ok}/${results.length} | ${percent(ok,
      results.length)} |`, "", "## Theo nhóm", "", "| Nhóm | Đạt | Tỉ lệ |", "|---|---|---|",
    ...rateRows(results, r => [[r.testCase.category, passed(r)]]), "", "## Theo tiêu chí", "",
    "| Tiêu chí | Đạt | Tỉ lệ |", "|---|---|---|", ...rateRows(results.filter(r => !r.error), r => Object.entries(r.checks)),
    "", "## Câu chưa đạt", "");
  for (const r of results.filter(r => !passed(r))) {
    const failed = r.error ?? Object.entries(r.checks).filter(([, good]) => !good).map(([name]) => name).join(", ");
    lines.push(`- **${r.testCase.id}** (${failed}): ${r.testCase.question}`);
    if (r.reply) lines.push(`  - tools: ${(r.reply.tools ?? []).join(", ") || "không"}; AI: ${r.reply.usedAi}`,
      `  - trả lời: ${r.reply.reply.replace(/\s+/g, " ").slice(0, 300)}`);
  }
  return lines.join("\n") + "\n";
}

async function main() {
  const args = parseArgs(process.argv.slice(2));
  const cases = JSON.parse(readFileSync(CASES_FILE, "utf8")).cases
    .filter(c => (c.kind ?? "chat") === "chat" && (!args.only || args.only.has(c.id)));
  const sessions = {};
  const results = [];
  for (const testCase of cases) {
    sessions[testCase.role] ??= await signIn(args.base, testCase.role);
    const reply = await ask(sessions[testCase.role], testCase.question);
    const result = reply.error ? { testCase, error: reply.error } : { testCase, reply, checks: grade(testCase.expect,
      reply) };
    results.push(result);
    process.stderr.write(`${passed(result) ? "ĐẠT " : "TRƯỢT"} ${testCase.id}\n`);
  }
  const text = report(results, results.some(r => Array.isArray(r.reply?.tools)));
  if (args.out) writeFileSync(args.out, text);
  if (args.raw) writeFileSync(args.raw, JSON.stringify(results, null, 2));
  process.stdout.write(text);
}

main().catch(error => {
  process.stderr.write(`${error.message}\n`);
  process.exit(1);
});
