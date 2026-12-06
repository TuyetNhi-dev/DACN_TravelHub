"use client";

import { useRef, useState } from "react";
import { Icon } from "@/components/ui/Icon";
import { useAssistantChat } from "@/hooks/useAssistantChat";
import { ASSISTANT_TITLE } from "@/lib/assistant";
import { ASSISTANT_PANEL_ID, AssistantPanel } from "./AssistantPanel";
import { ContactLinks } from "./ContactLinks";
import "@/styles/assistant.css";

/**
 * Floating "Hỏi Hành" button + panel on every customer page, with the other contact channels stacked above it.
 * The panel is mounted on first open and then only hidden, so the conversation survives closing it; it is lost on
 * reload because nothing is stored.
 */
export function AssistantLauncher() {
  const [open, setOpen] = useState(false);
  const [mounted, setMounted] = useState(false);
  const button = useRef<HTMLButtonElement>(null);
  const chat = useAssistantChat();

  function toggle() {
    setMounted(true);
    setOpen(current => !current);
  }

  function close() {
    setOpen(false);
    button.current?.focus();
  }

  return (
    <>
      {mounted && <AssistantPanel open={open} chat={chat} onClose={close} />}
      <div className={open ? "contact-dock is-chatting" : "contact-dock"}>
        <ContactLinks />
        <button ref={button} type="button" className={open ? "assistant-fab is-open" : "assistant-fab"}
          onClick={toggle} aria-expanded={open} aria-controls={mounted ? ASSISTANT_PANEL_ID : undefined}
          aria-label={open ? "Đóng trợ lý" : `Mở ${ASSISTANT_TITLE}`}>
          <Icon name={open ? "close" : "chat"} size={22} />
          <span className="assistant-fab-label">Hỏi Hành</span>
        </button>
      </div>
    </>
  );
}
