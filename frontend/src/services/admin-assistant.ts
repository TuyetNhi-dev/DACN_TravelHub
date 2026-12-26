import { apiPost } from "@/lib/api-client";
import { bool, itemEnvelope, list, str, type Row } from "@/lib/decode";
import { CARD_LABELS, isAdminLink } from "@/lib/admin/assistant";
import type { AssistantHistoryItem } from "@/types/assistant";
import type { AdminAssistantCard, AdminAssistantReply, AdminCardKind } from "@/types/admin-assistant";

const RESOURCE = "trợ lý vận hành";

function decodeCard(row: Row): AdminAssistantCard {
  return { kind: str(row, "kind", RESOURCE) as AdminCardKind, title: str(row, "title", RESOURCE),
    url: str(row, "url", RESOURCE) };
}

export function decodeAdminReply(row: Row): AdminAssistantReply {
  const cards = list(row.cards, decodeCard, RESOURCE).filter(card => card.kind in CARD_LABELS && isAdminLink(card.url));
  return { reply: str(row, "reply", RESOURCE), cards, usedAi: bool(row, "usedAi", RESOURCE) };
}

/** The server reads the scope from the session; the panel sends only the question and recent lines. */
export async function askAdminAssistant(message: string, history: AssistantHistoryItem[],
  signal?: AbortSignal): Promise<AdminAssistantReply> {
  return itemEnvelope(await apiPost("/api/admin/assistant/chat", { message, history }, signal), decodeAdminReply,
    RESOURCE);
}
