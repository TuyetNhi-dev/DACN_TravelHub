"use client";

import { Component, type ReactNode } from "react";
import { Icon } from "@/components/ui/Icon";
import { ADMIN_ASSISTANT_TITLE, ASSISTANT_CRASH_MESSAGE } from "@/lib/admin/assistant";

interface AssistantErrorBoundaryProps {
  children: ReactNode;
  onClose: () => void;
}

/** A render error inside the panel stays in the panel: the admin page under it keeps working. */
export class AssistantErrorBoundary extends Component<AssistantErrorBoundaryProps, { failed: boolean }> {
  state = { failed: false };

  static getDerivedStateFromError(): { failed: boolean } {
    return { failed: true };
  }

  render() {
    if (!this.state.failed) return this.props.children;
    return (
      <aside className="adm-ai-panel" aria-labelledby="admin-assistant-title">
        <header className="adm-ai-head">
          <h2 id="admin-assistant-title">{ADMIN_ASSISTANT_TITLE}</h2>
          <button type="button" className="adm-ai-close" onClick={this.props.onClose} aria-label="Đóng trợ lý">
            <Icon name="close" size={18} />
          </button>
        </header>
        <p className="sh-error adm-ai-crash" role="alert">{ASSISTANT_CRASH_MESSAGE}</p>
      </aside>
    );
  }
}
