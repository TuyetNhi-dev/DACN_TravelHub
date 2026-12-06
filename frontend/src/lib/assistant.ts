/** Pure rules of the assistant panel. Limits mirror AssistantRules on the server, which checks them again. */
import { formatDate, vietnamDay } from "@/lib/format";
import type { AssistantHistoryItem, AssistantLine } from "@/types/assistant";

export const ASSISTANT_NAME = "Hành";
export const ASSISTANT_TITLE = "Hành – trợ lý SàiHành";

export const MAX_MESSAGE_LENGTH = 500;
/** Lines sent back with each question (AssistantRules.MaxHistoryItems). */
export const MAX_HISTORY_ITEMS = 6;
/** Longest assistant line the server accepts back (AssistantRules.MaxAssistantLineLength). */
const MAX_ASSISTANT_LINE = 1500;
/** Problem JSON "code" of a 503 from the assistant (AssistantService.UnavailableCode). */
export const UNAVAILABLE_CODE = "assistant_unavailable";

export const ASSISTANT_SUGGESTIONS = [
  "Tour Tết 3 ngày từ Sài Gòn dưới 5 triệu",
  "Chính sách hủy tour",
  "Đi Đà Lạt tháng 12",
] as const;

export function canSend(text: string): boolean {
  const trimmed = text.trim();
  return trimmed.length > 0 && trimmed.length <= MAX_MESSAGE_LENGTH;
}

/**
 * "Thẻ tour đã hiển thị: Tour A (mã số 7)": appended to an assistant line sent back, so a follow-up such as "lịch
 * khởi hành tour đầu tiên" can name the tour id the tools need. Only ids and titles, never prices.
 */
export function cardNote(line: Pick<AssistantLine, "tours">): string {
  if (line.tours.length === 0) return "";
  return "\nThẻ tour đã hiển thị: " + line.tours.map(card => `${card.tour.title} (mã số ${card.tour.id})`).join("; ");
}

/** The last lines of the conversation, in the shape and limits the server accepts. */
export function buildHistory(lines: readonly AssistantLine[]): AssistantHistoryItem[] {
  return lines.slice(-MAX_HISTORY_ITEMS).map(line => {
    if (line.role === "user") return { role: line.role, text: line.text };
    const note = cardNote(line).slice(0, MAX_ASSISTANT_LINE / 2);
    return { role: line.role, text: line.text.slice(0, MAX_ASSISTANT_LINE - note.length) + note };
  });
}

export type ReplyBlock =
  | { kind: "paragraph"; text: string }
  | { kind: "bullets" | "steps"; items: string[] };

const BULLET = /^[•\-*]\s+/;
const STEP = /^\d{1,2}[.)]\s+/;

/**
 * Splits a reply into paragraphs and simple lists ("• ", "- " or "1. " lines). The parts are rendered as React
 * text, never as HTML, so nothing the model writes can become markup.
 */
export function replyBlocks(text: string): ReplyBlock[] {
  const blocks: ReplyBlock[] = [];
  for (const raw of text.replace(/\r\n/g, "\n").split("\n")) {
    const line = raw.trim();
    if (!line) continue;
    const kind = BULLET.test(line) ? "bullets" : STEP.test(line) ? "steps" : "paragraph";
    const last = blocks.at(-1);
    if (kind === "paragraph") blocks.push({ kind, text: line });
    else if (last && last.kind === kind) last.items.push(line.replace(kind === "bullets" ? BULLET : STEP, ""));
    else blocks.push({ kind, items: [line.replace(kind === "bullets" ? BULLET : STEP, "")] });
  }
  return blocks;
}

/** "Hôm nay", "Hôm qua" or "05/12/2026": the strip shown above the first line of each Vietnam day. */
export function dayLabel(sentAt: string, now: Date = new Date()): string {
  const day = vietnamDay(sentAt);
  const today = vietnamDay(now);
  if (day === today) return "Hôm nay";
  return day === vietnamDay(new Date(now.getTime() - 86_400_000)) ? "Hôm qua" : formatDate(day);
}

/** True when a day strip goes above line `index` (first line, or a new Vietnam day). */
export function startsNewDay(lines: readonly Pick<AssistantLine, "sentAt">[], index: number): boolean {
  return index === 0 || vietnamDay(lines[index].sentAt) !== vietnamDay(lines[index - 1].sentAt);
}

/** Plain tour search for the same words: the fallback when the assistant is unavailable. */
export function searchHref(text: string): string {
  const query = text.trim().slice(0, 100);
  return query ? `/tour?${new URLSearchParams({ q: query })}` : "/tour";
}

/** "123/500", shown under the box once the question gets long. */
export function lengthHint(text: string): string | null {
  return text.length >= MAX_MESSAGE_LENGTH * 0.8 ? `${text.length}/${MAX_MESSAGE_LENGTH}` : null;
}
