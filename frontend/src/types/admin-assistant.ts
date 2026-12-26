/** Mirrors TravelHub.Api.Features.AdminAssistant DTOs (POST /api/admin/assistant/chat). */
import type { AssistantHistoryItem } from "@/types/assistant";

export type AdminCardKind = "booking" | "departure" | "refund" | "service-request" | "audit";

/** A link to the admin page a tool result points at; built by the server, not by the model. */
export interface AdminAssistantCard {
  kind: AdminCardKind;
  title: string;
  url: string;
}

export interface AdminAssistantReply {
  reply: string;
  cards: AdminAssistantCard[];
  /** False when the answer was built by rules because Gemini is missing or failed. */
  usedAi: boolean;
}

/** One bubble of the panel; a question has no cards. */
export interface AdminAssistantLine {
  id: number;
  role: AssistantHistoryItem["role"];
  text: string;
  cards: AdminAssistantCard[];
  usedAi: boolean;
}

export type BriefingPriority = "high" | "medium" | "low";

/** One task of "Bản tin hôm nay"; found and ranked by server rules, never by the model. */
export interface AdminBriefingTask {
  priority: BriefingPriority;
  title: string;
  reason: string;
  card: AdminAssistantCard;
}

export interface AdminBriefing {
  summary: string;
  tasks: AdminBriefingTask[];
  usedAi: boolean;
}

export type DraftTarget = "service-request" | "booking";

/** Only text comes back: the server sends, saves and changes nothing. */
export interface AdminDraft {
  draft: string;
  /** False when the draft was built from system data by rules (no model, or a figure the tools did not return). */
  usedAi: boolean;
}

export interface AuditEvidence {
  /** Vietnam time, "HH:mm dd/MM/yyyy", as written by the server. */
  at: string;
  actor: string;
  text: string;
}

/** One point of "Rà soát": found by server rules, phrased as "cần xem xét", never as a verdict. */
export interface AuditFinding {
  severity: BriefingPriority;
  kind: string;
  title: string;
  explanation: string;
  evidence: AuditEvidence[];
  card: AdminAssistantCard;
}

export interface AdminReview {
  from: string;
  to: string;
  summary: string;
  findings: AuditFinding[];
  usedAi: boolean;
}
