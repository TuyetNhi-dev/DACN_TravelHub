"use client";

import { useEffect, useRef, useState } from "react";
import { ApiError } from "@/lib/api-client";
import { canSend } from "@/lib/assistant";
import { adminHistory } from "@/lib/admin/assistant";
import { askAdminAssistant } from "@/services/admin-assistant";
import type { AdminAssistantLine } from "@/types/admin-assistant";

/** Conversation of the open panel, kept in the browser only; the server stores nothing. */
export function useAdminAssistant() {
  const [lines, setLines] = useState<AdminAssistantLine[]>([]);
  const [sending, setSending] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const nextId = useRef(0);
  const pending = useRef<AbortController | null>(null);

  useEffect(() => () => pending.current?.abort(), []);

  async function send(text: string): Promise<boolean> {
    if (!canSend(text) || sending) return false;
    const question = text.trim();
    const history = adminHistory(lines);
    const asked: AdminAssistantLine = { id: nextId.current++, role: "user", text: question, cards: [], usedAi: true };
    setLines(current => [...current, asked]);
    setError(null);
    setSending(true);
    pending.current = new AbortController();
    try {
      const reply = await askAdminAssistant(question, history, pending.current.signal);
      setLines(current => [...current, { id: nextId.current++, role: "assistant", text: reply.reply,
        cards: reply.cards, usedAi: reply.usedAi }]);
      return true;
    } catch (caught) {
      if (pending.current?.signal.aborted) return false;
      setLines(current => current.filter(line => line.id !== asked.id));
      setError(caught instanceof ApiError ? caught.message : "Chưa gửi được câu hỏi. Vui lòng thử lại.");
      return false;
    } finally {
      setSending(false);
    }
  }

  return { lines, sending, error, send };
}
