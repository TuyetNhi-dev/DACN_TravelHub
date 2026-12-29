import { apiGet, apiPost } from "@/lib/api-client";
import { invalid, isRecord, itemEnvelope, list, listEnvelope, num, optStr, str, type Row } from "@/lib/decode";
import { decodeMessage } from "@/services/admin-service-requests";
import type { MyServiceRequestDetail, MyServiceRequestSummary } from "@/types/service-request";

const RESOURCE = "yêu cầu tư vấn";
const BASE = "/api/me/service-requests";

const path = (id: string, action = "") => `${BASE}/${encodeURIComponent(id)}${action}`;

function decodeSummary(row: Row): MyServiceRequestSummary {
  return {
    id: str(row, "id", RESOURCE),
    code: str(row, "code", RESOURCE),
    serviceType: str(row, "serviceType", RESOURCE),
    status: str(row, "status", RESOURCE),
    createdAt: str(row, "createdAt", RESOURCE),
    unreadMessages: num(row, "unreadMessages", RESOURCE),
    lastMessageAt: optStr(row, "lastMessageAt", RESOURCE),
  };
}

function decodeDetail(row: Row): MyServiceRequestDetail {
  if (!isRecord(row.summary) || !isRecord(row.details)) return invalid(RESOURCE);
  return {
    summary: decodeSummary(row.summary),
    customerNote: optStr(row, "customerNote", RESOURCE),
    details: row.details,
    messages: list(row.messages, decodeMessage, RESOURCE),
  };
}

export async function getMyServiceRequests(signal?: AbortSignal): Promise<MyServiceRequestSummary[]> {
  return listEnvelope(await apiGet(BASE, signal), decodeSummary, RESOURCE);
}

/** Opening a request marks the staff replies in it as read (server side). */
export async function getMyServiceRequest(id: string, signal?: AbortSignal): Promise<MyServiceRequestDetail> {
  return itemEnvelope(await apiGet(path(id), signal), decodeDetail, RESOURCE);
}

/** Requests with a staff reply not opened yet (red dot in the account menu). */
export async function getMyUnreadRequestCount(signal?: AbortSignal): Promise<number> {
  return itemEnvelope(await apiGet(`${BASE}/unread-count`, signal), row => num(row, "count", RESOURCE), RESOURCE);
}

export async function replyToMyServiceRequest(id: string, message: string): Promise<MyServiceRequestDetail> {
  return itemEnvelope(await apiPost(path(id, "/messages"), { message }), decodeDetail, RESOURCE);
}
