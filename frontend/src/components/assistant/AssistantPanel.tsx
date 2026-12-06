"use client";

import Link from "next/link";
import { Fragment, useEffect, useRef, useState, type KeyboardEvent } from "react";
import { Icon } from "@/components/ui/Icon";
import type { AssistantFailure, useAssistantChat } from "@/hooks/useAssistantChat";
import { ASSISTANT_NAME, ASSISTANT_SUGGESTIONS, dayLabel, searchHref, startsNewDay } from "@/lib/assistant";
import type { AssistantLine } from "@/types/assistant";
import { AssistantChips } from "./AssistantChips";
import { AssistantComposer } from "./AssistantComposer";
import { AssistantHeader } from "./AssistantHeader";
import { AssistantMessage } from "./AssistantMessage";

export const ASSISTANT_PANEL_ID = "assistant-panel";
const INPUT_ID = "assistant-input";
const TITLE_ID = "assistant-title";

interface AssistantPanelProps {
  open: boolean;
  chat: ReturnType<typeof useAssistantChat>;
  onClose: () => void;
}

/** Follow-ups of the last reply; the starter questions before the first one. */
function chipsFor(lines: readonly AssistantLine[]): { items: readonly string[]; isFollowUp: boolean } {
  const last = lines.at(-1);
  if (!last) return { items: ASSISTANT_SUGGESTIONS, isFollowUp: false };
  return { items: last.role === "assistant" ? last.followUps : [], isFollowUp: true };
}

/**
 * Non-modal chat panel: the page stays usable beside it on desktop, where it can also be expanded to the full
 * window; on phones it always fills the screen.
 */
export function AssistantPanel({ open, chat, onClose }: AssistantPanelProps) {
  const [draft, setDraft] = useState("");
  const [expanded, setExpanded] = useState(false);
  const log = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (open) document.getElementById(INPUT_ID)?.focus();
  }, [open]);

  useEffect(() => {
    if (log.current) log.current.scrollTop = log.current.scrollHeight;
  }, [chat.lines.length, chat.sending, chat.failure]);

  async function ask(text: string) {
    setDraft("");
    // A failed question comes back into the box (keep the user's input on error).
    if (!(await chat.send(text))) setDraft(current => current || text);
  }

  function clear() {
    chat.reset();
    setDraft("");
    document.getElementById(INPUT_ID)?.focus();
  }

  function onKeyDown(event: KeyboardEvent<HTMLElement>) {
    if (event.key === "Escape") onClose();
  }

  return (
    <section id={ASSISTANT_PANEL_ID} className={expanded ? "assistant-panel is-expanded" : "assistant-panel"}
      role="dialog" aria-modal="false" aria-labelledby={TITLE_ID} hidden={!open} onKeyDown={onKeyDown}>
      <AssistantHeader titleId={TITLE_ID} canClear={chat.lines.length > 0} expanded={expanded} onClear={clear}
        onToggleExpand={() => setExpanded(current => !current)} onClose={onClose} />
      <div className="assistant-log" ref={log} role="log" aria-live="polite" aria-relevant="additions">
        {chat.lines.length === 0 && !chat.sending && <Welcome />}
        <Lines lines={chat.lines} onNavigate={onClose} />
        {chat.sending && <Typing />}
        {chat.failure && <FailureNotice failure={chat.failure} onNavigate={onClose} />}
      </div>
      <AssistantChips {...chipsFor(chat.lines)} disabled={chat.sending} onPick={text => void ask(text)} />
      <AssistantComposer inputId={INPUT_ID} value={draft} onChange={setDraft} onSubmit={text => void ask(text)}
        sending={chat.sending} />
    </section>
  );
}

/** The bubbles, with a day strip above the first line of each Vietnam day. */
function Lines({ lines, onNavigate }: { lines: readonly AssistantLine[]; onNavigate: () => void }) {
  return (
    <ol className="assistant-lines">
      {lines.map((line, index) => (
        <Fragment key={line.id}>
          {startsNewDay(lines, index) && <li className="assistant-day"><span>{dayLabel(line.sentAt)}</span></li>}
          <AssistantMessage line={line} onNavigate={onNavigate} />
        </Fragment>
      ))}
    </ol>
  );
}

function Welcome() {
  return (
    <div className="assistant-welcome">
      <p>
        <strong>Xin chào, mình là {ASSISTANT_NAME}!</strong> {ASSISTANT_NAME} gợi ý tour trong nước của SàiHành,
        tra lịch khởi hành, kỳ nghỉ lễ và giải đáp chính sách, thanh toán, hủy đơn.
      </p>
      <p>Bạn cho {ASSISTANT_NAME} biết nơi khởi hành, thời gian đi và ngân sách để gợi ý sát hơn nhé.</p>
    </div>
  );
}

function Typing() {
  return (
    <p className="assistant-typing" role="status">
      <span aria-hidden="true"><i /><i /><i /></span>{ASSISTANT_NAME} đang soạn…
    </p>
  );
}

function FailureNotice({ failure, onNavigate }: { failure: AssistantFailure; onNavigate: () => void }) {
  return (
    <div className={`assistant-failure is-${failure.kind}`} role="alert">
      <Icon name="alert" size={18} />
      <div>
        <p><strong>{failure.message}</strong></p>
        {failure.kind === "unavailable" ? (
          <p>
            Bạn vẫn có thể{" "}
            <Link href={searchHref(failure.question)} onClick={onNavigate}>tìm tour bằng tìm kiếm thường</Link>
            {" "}hoặc xem <Link href="/tro-giup" onClick={onNavigate}>trang Trợ giúp</Link>.
          </p>
        ) : <p>Câu hỏi vẫn nằm trong ô bên dưới, bấm gửi để thử lại.</p>}
      </div>
    </div>
  );
}
