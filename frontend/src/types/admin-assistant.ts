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
