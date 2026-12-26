"use client";

import { useEffect, useRef, useState } from "react";
import { ApiError } from "@/lib/api-client";
import { getAdminBriefing } from "@/services/admin-assistant";
import type { AdminBriefing } from "@/types/admin-assistant";

export type BriefingState =
  | { status: "idle" }
  | { status: "loading" }
  | { status: "ready"; briefing: AdminBriefing }
  | { status: "error"; message: string };

/** Loaded on demand only: the briefing may call the model, so opening the dashboard does not. */
export function useAdminBriefing() {
  const [state, setState] = useState<BriefingState>({ status: "idle" });
  const pending = useRef<AbortController | null>(null);

  useEffect(() => () => pending.current?.abort(), []);

  async function load() {
    pending.current?.abort();
    pending.current = new AbortController();
    setState({ status: "loading" });
    try {
      setState({ status: "ready", briefing: await getAdminBriefing(pending.current.signal) });
    } catch (caught) {
      if (pending.current.signal.aborted) return;
      setState({ status: "error",
        message: caught instanceof ApiError ? caught.message : "Chưa tải được bản tin. Vui lòng thử lại." });
    }
  }

  return { state, load };
}
