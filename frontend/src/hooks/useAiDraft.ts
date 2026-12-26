"use client";

import { useEffect, useRef, useState } from "react";
import { ApiError } from "@/lib/api-client";
import { requestDraft } from "@/services/admin-assistant";
import type { DraftTarget } from "@/types/admin-assistant";

/** The draft lives in this box only: editing it changes nothing on the server, and nothing is ever sent. */
export function useAiDraft(target: DraftTarget, id: string) {
  const [text, setText] = useState("");
  const [usedAi, setUsedAi] = useState<boolean | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const pending = useRef<AbortController | null>(null);

  useEffect(() => () => pending.current?.abort(), []);

  async function generate() {
    pending.current?.abort();
    pending.current = new AbortController();
    setBusy(true);
    setError(null);
    try {
      const draft = await requestDraft(target, id, pending.current.signal);
      setText(draft.draft);
      setUsedAi(draft.usedAi);
    } catch (caught) {
      if (pending.current.signal.aborted) return;
      setError(caught instanceof ApiError ? caught.message : "Chưa soạn được bản nháp. Vui lòng thử lại.");
    } finally {
      setBusy(false);
    }
  }

  return { text, setText, usedAi, busy, error, generate };
}
