/** Pure helpers of the back-office assistant panel. Tested in tests/admin-assistant.test.cjs. */
import { MAX_HISTORY_ITEMS } from "@/lib/assistant";
import type { AssistantHistoryItem } from "@/types/assistant";
import type { AdminAssistantLine, AdminCardKind, BriefingPriority, DraftTarget } from "@/types/admin-assistant";

/** Same cap as AssistantRules.MaxAssistantLineLength on the server. */
const MAX_HISTORY_TEXT = 1500;

export const ADMIN_ASSISTANT_TITLE = "Trợ lý vận hành";
export const ASSISTANT_CRASH_MESSAGE = "Trợ lý tạm thời không trả lời được. Đóng và mở lại để thử tiếp.";
export const DRAFT_NOTICE = "Trợ lý chỉ đọc số liệu và soạn nháp; mọi thao tác vẫn do bạn thực hiện.";

const STAFF_QUESTIONS = ["Đơn đối tác nào chờ xác nhận quá lâu?", "Tra cứu một đơn theo mã"];
const MANAGER_QUESTIONS = ["Hôm nay có việc gì cần làm?", "Lịch nào chưa đủ khách tối thiểu?",
  "Hoàn tiền nào đang chờ duyệt?", "Doanh thu 30 ngày qua thế nào?"];
const ADMIN_QUESTIONS = [...MANAGER_QUESTIONS, "Nhật ký có gì cần xem xét?"];

/** Suggestions follow the highest role shown in the top bar (AdminContextDto.role). */
export function suggestionsFor(role: string): readonly string[] {
  if (role === "ADMIN") return ADMIN_QUESTIONS;
  if (role === "BRANCH_MANAGER") return MANAGER_QUESTIONS;
  return STAFF_QUESTIONS;
}

export const CARD_LABELS: Record<AdminCardKind, string> = {
  booking: "Đơn hàng", departure: "Lịch khởi hành", refund: "Hoàn tiền", "service-request": "Yêu cầu dịch vụ",
  audit: "Nhật ký",
};

/** Cards may only open admin pages: anything else from the server is dropped rather than rendered as a link. */
export function isAdminLink(url: string): boolean {
  return url.startsWith("/admin/") && !url.startsWith("//");
}

export function adminHistory(lines: readonly AdminAssistantLine[]): AssistantHistoryItem[] {
  return lines.slice(-MAX_HISTORY_ITEMS).map(line => ({ role: line.role, text: line.text.slice(0, MAX_HISTORY_TEXT) }));
}

export const PRIORITY_LABELS: Record<BriefingPriority, string> = { high: "Gấp", medium: "Cần làm", low: "Nhắc việc" };

export const DRAFT_LABEL = "Bản nháp do AI soạn – kiểm tra trước khi gửi";
export const RULE_DRAFT_NOTE = "Soạn theo mẫu từ số liệu hệ thống (không dùng AI).";

export const DRAFT_TARGETS: Record<DraftTarget, { title: string; button: string; note: string }> = {
  "service-request": { title: "Trả lời khách", button: "Soạn nháp bằng AI",
    note: "Soạn thư trả lời với tối đa 3 lịch còn nhận khách, đúng giá và ngày trong hệ thống. Không tự gửi." },
  booking: { title: "Tóm tắt đơn", button: "Soạn nháp bằng AI",
    note: "Tóm tắt trạng thái, bước tiếp theo, hạn thanh toán, ghi chú hành khách và thay đổi gần đây." },
};

/** Periods offered on /admin/ra-soat; the server caps at 90 days. */
export const REVIEW_DAYS = [7, 30, 90] as const;
export const DEFAULT_REVIEW_DAYS = 30;
