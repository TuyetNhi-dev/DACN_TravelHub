/** Mirrors TravelHub.Api.Features.Assistant DTOs (POST /api/assistant/chat). */
import type { TourSummary } from "@/types/tour";

export type AssistantRole = "user" | "assistant";

/** A line sent back with the next question; the server keeps no history. */
export interface AssistantHistoryItem {
  role: AssistantRole;
  text: string;
}

export interface AssistantSource {
  title: string;
  url: string;
}

/** Mirrors AssistantTourCardDto: the date shown and its seats left are system data, read after the turn. */
export interface AssistantTourCard {
  tour: TourSummary;
  nextDepartureDate: string | null;
  availableSeats: number | null;
}

/** Cards come from the catalogue tools the model called: prices, dates and seats are system data, not model text. */
export interface AssistantReply {
  reply: string;
  tours: AssistantTourCard[];
  sources: AssistantSource[];
  /** 2–3 "hỏi tiếp" questions built by the server from what the tools found. */
  followUps: string[];
}

/** One bubble of the panel. */
export interface AssistantLine {
  id: number;
  role: AssistantRole;
  text: string;
  /** When the line was added, as an ISO instant (shown in Vietnam time). */
  sentAt: string;
  tours: AssistantTourCard[];
  sources: AssistantSource[];
  followUps: string[];
}
