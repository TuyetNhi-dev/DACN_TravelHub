import { apiGet } from "@/lib/api-client";
import { itemEnvelope } from "@/lib/decode";
import { decodeAdminStats } from "@/lib/admin/stats-decode";
import { query } from "@/services/admin-catalog";
import type { AdminStats, StatsFilter } from "@/types/admin-stats";

/** Read-only figures of /admin/thong-ke; the API checks role (manager or admin) and scope. */
export async function getAdminStats(filter: StatsFilter, scope: string, signal?: AbortSignal): Promise<AdminStats> {
  const search = query({ from: filter.from, to: filter.to, serviceType: filter.serviceType, scope });
  return itemEnvelope(await apiGet(`/api/admin/stats${search}`, signal), decodeAdminStats, "thống kê");
}
