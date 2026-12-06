"use client";

import { useState } from "react";
import { usePathname } from "next/navigation";
import { Icon } from "@/components/ui/Icon";
import { useAssistantChat } from "@/hooks/useAssistantChat";
import { useDisclosureMenu } from "@/hooks/useDisclosureMenu";
import { ASSISTANT_PANEL_ID, AssistantPanel } from "./AssistantPanel";
import { CONTACT_MENU_ID, ContactMenu } from "./ContactMenu";
import "@/styles/assistant.css";

/**
 * Floating "Liên hệ" button on every customer page: it opens the channel list (Hành, Zalo, Messenger, hotline);
 * while Hành's panel is open it closes the panel instead. The panel is mounted on first open and then only hidden,
 * so the conversation survives closing it; it is lost on reload because nothing is stored.
 */
export function AssistantLauncher() {
  const [open, setOpen] = useState(false);
  const [mounted, setMounted] = useState(false);
  const {
    open: menuOpen, wrapperRef, triggerRef, close: closeMenu, onTriggerClick, onTriggerKeyDown, onPanelKeyDown,
  } = useDisclosureMenu(usePathname());
  const chat = useAssistantChat();

  function openAssistant() {
    closeMenu(false);
    setMounted(true);
    setOpen(true);
  }

  function closePanel() {
    setOpen(false);
    triggerRef.current?.focus();
  }

  return (
    <>
      {mounted && <AssistantPanel open={open} chat={chat} onClose={closePanel} />}
      <div ref={wrapperRef} className="contact-dock">
        <ContactMenu open={menuOpen && !open} onAssistant={openAssistant} onKeyDown={onPanelKeyDown}
          onNavigate={() => closeMenu(false)} />
        <button ref={triggerRef} type="button" className={open ? "assistant-fab is-open" : "assistant-fab"}
          onClick={open ? closePanel : onTriggerClick} onKeyDown={open ? undefined : onTriggerKeyDown}
          aria-expanded={open || menuOpen} aria-controls={open ? ASSISTANT_PANEL_ID : CONTACT_MENU_ID}
          aria-label={open ? "Đóng trợ lý" : "Liên hệ SàiHành"}>
          <Icon name={open || menuOpen ? "close" : "chat"} size={22} />
          <span className="assistant-fab-label">{open ? "Đóng" : "Liên hệ"}</span>
        </button>
      </div>
    </>
  );
}
