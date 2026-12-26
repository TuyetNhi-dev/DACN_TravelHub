import { apiGet, apiPost } from "@/lib/api-client";
import { bool, invalid, isRecord, isoDate, itemEnvelope, list, str, type Row } from "@/lib/decode";
import { CARD_LABELS, PRIORITY_LABELS, isAdminLink } from "@/lib/admin/assistant";
import type { AssistantHistoryItem } from "@/types/assistant";
import type {
  AdminAssistantCard, AdminAssistantReply, AdminBriefing, AdminBriefingTask, AdminCardKind, AdminDraft,
  AdminReview, AuditFinding, BriefingPriority, DraftTarget,
} from "@/types/admin-assistant";

const RESOURCE = "trợ lý vận hành";

function decodeCard(row: Row): AdminAssistantCard {
  return { kind: str(row, "kind", RESOURCE) as AdminCardKind, title: str(row, "title", RESOURCE),
    url: str(row, "url", RESOURCE) };
}

/** Only known kinds that open an admin page are kept: a card never links out of the back office. */
function safeCard(card: AdminAssistantCard): boolean {
  return card.kind in CARD_LABELS && isAdminLink(card.url);
}

export function decodeAdminReply(row: Row): AdminAssistantReply {
  const cards = list(row.cards, decodeCard, RESOURCE).filter(safeCard);
  return { reply: str(row, "reply", RESOURCE), cards, usedAi: bool(row, "usedAi", RESOURCE) };
}

/** The server reads the scope from the session; the panel sends only the question and recent lines. */
export async function askAdminAssistant(message: string, history: AssistantHistoryItem[],
  signal?: AbortSignal): Promise<AdminAssistantReply> {
  return itemEnvelope(await apiPost("/api/admin/assistant/chat", { message, history }, signal), decodeAdminReply,
    RESOURCE);
}

function decodeTask(row: Row): AdminBriefingTask {
  return { priority: str(row, "priority", RESOURCE) as BriefingPriority, title: str(row, "title", RESOURCE),
    reason: str(row, "reason", RESOURCE), card: isRecord(row.card) ? decodeCard(row.card) : invalid(RESOURCE) };
}

export function decodeBriefing(row: Row): AdminBriefing {
  const tasks = list(row.tasks, decodeTask, RESOURCE)
    .filter(task => task.priority in PRIORITY_LABELS && safeCard(task.card));
  return { summary: str(row, "summary", RESOURCE), tasks, usedAi: bool(row, "usedAi", RESOURCE) };
}

/** "Bản tin hôm nay": whole scope of the session, ranked by server rules. */
export async function getAdminBriefing(signal?: AbortSignal): Promise<AdminBriefing> {
  return itemEnvelope(await apiGet("/api/admin/assistant/briefing", signal), decodeBriefing, RESOURCE);
}

export function decodeDraft(row: Row): AdminDraft {
  return { draft: str(row, "draft", RESOURCE), usedAi: bool(row, "usedAi", RESOURCE) };
}

const DRAFT_ROUTES: Record<DraftTarget, string> = { "service-request": "service-requests", booking: "bookings" };

export function draftPath(target: DraftTarget, id: string): string {
  return `/api/admin/assistant/drafts/${DRAFT_ROUTES[target]}/${encodeURIComponent(id)}`;
}

/** A draft for staff to read, edit and copy; nothing is sent to the customer. */
export async function requestDraft(target: DraftTarget, id: string, signal?: AbortSignal): Promise<AdminDraft> {
  return itemEnvelope(await apiPost(draftPath(target, id), {}, signal), decodeDraft, RESOURCE);
}

function decodeFinding(row: Row): AuditFinding {
  return {
    severity: str(row, "severity", RESOURCE) as BriefingPriority, kind: str(row, "kind", RESOURCE),
    title: str(row, "title", RESOURCE), explanation: str(row, "explanation", RESOURCE),
    evidence: list(row.evidence, e => ({ at: str(e, "at", RESOURCE), actor: str(e, "actor", RESOURCE),
      text: str(e, "text", RESOURCE) }), RESOURCE),
    card: isRecord(row.card) ? decodeCard(row.card) : invalid(RESOURCE),
  };
}

export function decodeReview(row: Row): AdminReview {
  const findings = list(row.findings, decodeFinding, RESOURCE)
    .filter(finding => finding.severity in PRIORITY_LABELS && safeCard(finding.card));
  return { from: isoDate(row, "from", RESOURCE), to: isoDate(row, "to", RESOURCE),
    summary: str(row, "summary", RESOURCE), findings, usedAi: bool(row, "usedAi", RESOURCE) };
}

/** "Rà soát" (admins only): findings over the last N days with a summary. */
export async function getAdminReview(days: number, signal?: AbortSignal): Promise<AdminReview> {
  return itemEnvelope(await apiGet(`/api/admin/assistant/review?days=${days}`, signal), decodeReview, RESOURCE);
}
