"use client";

import Link from "next/link";
import { useEffect, useRef, useState } from "react";
import { AssistantComposer } from "@/components/assistant/AssistantComposer";
import { AssistantText } from "@/components/assistant/AssistantText";
import { Icon } from "@/components/ui/Icon";
import { useAdminAssistant } from "@/hooks/useAdminAssistant";
import { ADMIN_ASSISTANT_TITLE, CARD_LABELS, DRAFT_NOTICE, suggestionsFor } from "@/lib/admin/assistant";
import type { AdminAssistantLine } from "@/types/admin-assistant";
import { useAdmin } from "../shell/AdminProvider";
import "@/styles/assistant.css";

const INPUT_ID = "admin-assistant-input";

function Bubble({ line, onNavigate }: { line: AdminAssistantLine; onNavigate: () => void }) {
  if (line.role === "user") return <li className="adm-ai-line is-user"><p>{line.text}</p></li>;
  return (
    <li className="adm-ai-line">
      {!line.usedAi && <p className="adm-ai-fallback">Tổng hợp theo quy tắc (không dùng AI)</p>}
      <AssistantText text={line.text} />
      {line.cards.length > 0 && (
        <ul className="adm-ai-cards">
          {line.cards.map(card => (
            <li key={card.url}>
              <Link href={card.url} onClick={onNavigate}>
                <span className="adm-ai-card-kind">{CARD_LABELS[card.kind]}</span>
                {card.title}
              </Link>
            </li>
          ))}
        </ul>
      )}
    </li>
  );
}

function Suggestions({ role, onPick }: { role: string; onPick: (question: string) => void }) {
  return (
    <div className="adm-ai-suggestions">
      {suggestionsFor(role).map(question => (
        <button key={question} type="button" className="btn btn-outline btn-small" onClick={() => onPick(question)}>
          {question}
        </button>
      ))}
    </div>
  );
}

/** Right-hand chat panel of the back office: read-only answers and drafts, scoped by the session on the server. */
export function AdminAssistantPanel({ onClose }: { onClose: () => void }) {
  const { context } = useAdmin();
  const { lines, sending, error, send } = useAdminAssistant();
  const [draft, setDraft] = useState("");
  const end = useRef<HTMLLIElement>(null);

  useEffect(() => {
    document.getElementById(INPUT_ID)?.focus();
  }, []);
  // Braces matter: Chrome now returns a Promise from scrollIntoView, and React would call it as the effect cleanup.
  useEffect(() => {
    end.current?.scrollIntoView({ block: "end" });
  }, [lines.length, sending]);

  async function submit(text: string) {
    setDraft("");
    if (!(await send(text))) setDraft(text);
  }

  return (
    <aside className="adm-ai-panel" aria-labelledby="admin-assistant-title">
      <header className="adm-ai-head">
        <h2 id="admin-assistant-title">{ADMIN_ASSISTANT_TITLE}</h2>
        <button type="button" className="adm-ai-close" onClick={onClose} aria-label="Đóng trợ lý">
          <Icon name="close" size={18} />
        </button>
      </header>
      <ol className="adm-ai-log" aria-live="polite">
        {lines.map(line => <Bubble key={line.id} line={line} onNavigate={onClose} />)}
        {sending && <li className="adm-ai-line" role="status">Đang tra số liệu…</li>}
        <li ref={end} aria-hidden="true" />
      </ol>
      {lines.length === 0 && <Suggestions role={context.role} onPick={submit} />}
      {error && <p className="sh-error" role="alert">{error}</p>}
      <AssistantComposer inputId={INPUT_ID} value={draft} onChange={setDraft} onSubmit={submit} sending={sending}
        placeholder="Hỏi về đơn, lịch, hoàn tiền…" note={DRAFT_NOTICE} />
    </aside>
  );
}
