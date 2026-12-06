"use client";

import { useState } from "react";
import { Icon } from "@/components/ui/Icon";

interface AssistantChipsProps {
  /** Suggested first questions, or the follow-ups the server sent with the last reply. */
  items: readonly string[];
  isFollowUp: boolean;
  disabled: boolean;
  onPick: (text: string) => void;
}

const LIST_ID = "assistant-chips-list";

/** The collapsible row of question buttons above the box. Hidden when there is nothing to suggest. */
export function AssistantChips({ items, isFollowUp, disabled, onPick }: AssistantChipsProps) {
  const [collapsed, setCollapsed] = useState(false);
  if (items.length === 0) return null;
  return (
    <div className="assistant-chips">
      <button type="button" className="assistant-chips-toggle" aria-expanded={!collapsed} aria-controls={LIST_ID}
        onClick={() => setCollapsed(current => !current)}>
        {isFollowUp ? "Gợi ý hỏi tiếp" : "Thử hỏi"}
        <span className={collapsed ? "assistant-chevron" : "assistant-chevron is-open"}>
          <Icon name="chevron" size={14} />
        </span>
        <span className="sr-only">{collapsed ? " (đang thu gọn)" : ""}</span>
      </button>
      <ul id={LIST_ID} className="assistant-chips-list" hidden={collapsed}>
        {items.map(text => (
          <li key={text}>
            <button type="button" onClick={() => onPick(text)} disabled={disabled}>{text}</button>
          </li>
        ))}
      </ul>
    </div>
  );
}
