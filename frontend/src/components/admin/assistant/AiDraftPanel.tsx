"use client";

import { useId, useState } from "react";
import { useAiDraft } from "@/hooks/useAiDraft";
import { DRAFT_LABEL, DRAFT_TARGETS, RULE_DRAFT_NOTE } from "@/lib/admin/assistant";
import type { DraftTarget } from "@/types/admin-assistant";

const DRAFT_ROWS = 10;

function CopyButton({ text }: { text: string }) {
  const [status, setStatus] = useState<string | null>(null);
  async function copy() {
    try {
      await navigator.clipboard.writeText(text);
      setStatus("Đã chép vào bộ nhớ tạm.");
    } catch {
      setStatus("Trình duyệt chặn sao chép: hãy chọn và chép thủ công.");
    }
  }
  return (
    <>
      <button type="button" className="btn btn-outline btn-small" onClick={copy} disabled={!text.trim()}>
        Sao chép
      </button>
      {status && <span className="adm-note" role="status">{status}</span>}
    </>
  );
}

/** "Soạn nháp bằng AI": an editable draft with a copy button. It is never sent or saved by the system. */
export function AiDraftPanel({ target, id }: { target: DraftTarget; id: string }) {
  const labels = DRAFT_TARGETS[target];
  const { text, setText, usedAi, busy, error, generate } = useAiDraft(target, id);
  const boxId = useId();
  return (
    <section className="adm-panel adm-ai-draft" aria-labelledby={`${boxId}-title`}>
      <h2 id={`${boxId}-title`}>{labels.title}</h2>
      <p className="adm-note">{labels.note}</p>
      <button type="button" className="btn btn-outline btn-small" onClick={generate} disabled={busy}>
        {busy ? "Đang soạn…" : usedAi === null ? labels.button : "Soạn lại"}
      </button>
      {error && <p className="sh-error" role="alert">{error}</p>}
      {usedAi !== null && (
        <div className="adm-ai-draft-box">
          <label htmlFor={boxId} className="adm-ai-draft-label">{DRAFT_LABEL}</label>
          {!usedAi && <p className="adm-note">{RULE_DRAFT_NOTE}</p>}
          <textarea id={boxId} value={text} rows={DRAFT_ROWS} onChange={event => setText(event.target.value)} />
          <div className="adm-actions"><CopyButton text={text} /></div>
        </div>
      )}
    </section>
  );
}
