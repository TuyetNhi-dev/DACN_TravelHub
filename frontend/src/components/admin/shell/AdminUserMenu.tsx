"use client";

import { useId } from "react";
import { usePathname } from "next/navigation";
import { Icon } from "@/components/ui/Icon";
import { useDisclosureMenu } from "@/hooks/useDisclosureMenu";
import { useSignOut } from "@/hooks/useSignOut";
import { nameInitials } from "@/lib/auth";
import { useAdmin } from "./AdminProvider";

/**
 * Name and role in the top bar open a menu with "Đăng xuất", so signing out does not depend on scrolling the
 * sidebar. Click or keyboard only (Enter, Space, arrows; Esc and a click outside close it), like AccountMenu.
 */
export function AdminUserMenu() {
  const { context } = useAdmin();
  const { open, wrapperRef, triggerRef, close, onTriggerClick, onTriggerKeyDown, onPanelKeyDown, onBlur } =
    useDisclosureMenu(usePathname());
  const { busy, error, signOut } = useSignOut(() => close(false));
  const panelId = useId();
  return (
    <div ref={wrapperRef} className={`account-menu adm-user-menu${open ? " is-open" : ""}`} onBlur={onBlur}>
      <button ref={triggerRef} type="button" className="account-trigger" aria-expanded={open}
        aria-controls={panelId} aria-label={`Tài khoản: ${context.fullName} · ${context.role}`}
        onClick={onTriggerClick} onKeyDown={onTriggerKeyDown}>
        <span className="auth-avatar" aria-hidden="true">{nameInitials(context.fullName)}</span>
        <span className="adm-user-name" aria-hidden="true">{context.fullName}<small>{context.role}</small></span>
        <Icon name="chevron" size={16} />
      </button>
      <div id={panelId} className="account-panel" hidden={!open} onKeyDown={onPanelKeyDown}>
        {error && <p className="sh-error" role="alert">{error}</p>}
        <div className="account-signout">
          <button type="button" data-menu-item onClick={() => void signOut()} disabled={busy}>
            <Icon name="logout" size={18} />{busy ? "Đang đăng xuất…" : "Đăng xuất"}
          </button>
        </div>
      </div>
    </div>
  );
}
