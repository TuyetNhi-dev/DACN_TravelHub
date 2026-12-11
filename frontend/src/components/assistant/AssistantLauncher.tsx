"use client";

import { useRef, useState } from "react";
import { Icon } from "@/components/ui/Icon";
import { useAssistantChat } from "@/hooks/useAssistantChat";
import { ASSISTANT_TITLE } from "@/lib/assistant";
import { AssistantAvatar } from "./AssistantAvatar";
import { ASSISTANT_PANEL_ID, AssistantPanel } from "./AssistantPanel";
import { BackToTop } from "./BackToTop";
import { ContactLinks } from "./ContactLinks";
import "@/styles/assistant.css";

/**
 * Floating "Hỏi Hành" button (Hành's avatar) + panel on every customer page, with the contact button above it and
 * "Lên đầu trang" above that once the page is scrolled.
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
        {!open && <BackToTop />}
        <ContactLinks />
        <button ref={button} type="button" className={open ? "assistant-fab is-open" : "assistant-fab"}
          onClick={toggle} aria-expanded={open} aria-controls={mounted ? ASSISTANT_PANEL_ID : undefined}
          aria-label={open ? "Đóng trợ lý" : `Hỏi Hành – mở ${ASSISTANT_TITLE}`} title={open ? undefined : "Hỏi Hành"}>
          {open ? <Icon name="close" size={22} /> : <AssistantAvatar size={56} />}
        </button>
      </div>
    </>
  );
}
