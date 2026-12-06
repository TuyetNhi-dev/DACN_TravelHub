import { apiPost } from "@/lib/api-client";
import { invalid, isRecord, itemEnvelope, list, optIsoDate, optNum, str, type Row } from "@/lib/decode";
import { decodeTour } from "@/services/tours";
import type { AssistantHistoryItem, AssistantReply, AssistantTourCard } from "@/types/assistant";

const RESOURCE = "trợ lý";

function decodeCard(row: Row): AssistantTourCard {
  return {
    tour: isRecord(row.tour) ? decodeTour(row.tour) : invalid(RESOURCE),
    nextDepartureDate: optIsoDate(row, "nextDepartureDate", RESOURCE),
    availableSeats: optNum(row, "availableSeats", RESOURCE),
  };
}

function decodeReply(row: Row): AssistantReply {
  return {
    reply: str(row, "reply", RESOURCE),
    tours: list(row.tours, decodeCard, RESOURCE),
    sources: list(row.sources, s => ({ title: str(s, "title", RESOURCE), url: str(s, "url", RESOURCE) }), RESOURCE),
    followUps: Array.isArray(row.followUps) ? row.followUps.filter(item => typeof item === "string") : [],
  };
}

/** One question with the recent lines; the server stores nothing. */
export async function askAssistant(message: string, history: AssistantHistoryItem[],
  signal?: AbortSignal): Promise<AssistantReply> {
  return itemEnvelope(await apiPost("/api/assistant/chat", { message, history }, signal), decodeReply, RESOURCE);
}
