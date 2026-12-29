"use client";

import { MessageComposer } from "@/components/service-requests/MessageComposer";
import { MessageThread } from "@/components/service-requests/MessageThread";
import { useAiDraft } from "@/hooks/useAiDraft";
import { DRAFT_TARGETS, RULE_DRAFT_NOTE } from "@/lib/admin/assistant";
import { EMAIL_FAILED, STAFF, emailNote } from "@/lib/service-request-messages";
import { resendServiceRequestReply, sendServiceRequestReply } from "@/services/admin-service-requests";
import type { ServiceRequestDetail, ServiceRequestMessage } from "@/types/service-request";
import { useAction } from "./ServiceRequestFollowUp";

interface RepliesProps {
  detail: ServiceRequestDetail;
  onChanged: (detail: ServiceRequestDetail) => void;
}

/**
 * "Trả lời khách": the AI draft only fills the box; a person edits it and presses "Gửi trả lời". The reply is
 * saved even when the email fails, and that message then offers "Gửi lại".
 */
export function ServiceRequestReplies({ detail, onChanged }: RepliesProps) {
  const { id } = detail.summary;
  const draft = useAiDraft("service-request", id);
  const action = useAction(onChanged);

  async function send(message: string) {
    const sent = await action.run(() => sendServiceRequestReply(id, message));
    if (sent) draft.setText("");
    return sent;
  }

  const footer = (message: ServiceRequestMessage) => message.sender === STAFF && (
    <EmailLine message={message} busy={action.busy}
      onResend={() => void action.run(() => resendServiceRequestReply(id, message.id))} />
  );

  return (
    <section className="admin-card" aria-labelledby="reply-title">
      <h2 id="reply-title">Trả lời khách</h2>
      <MessageThread messages={detail.messages} viewer="staff" footer={footer} />
      {action.error && <p className="sh-error" role="alert">{action.error}</p>}
      {draft.error && <p className="sh-error" role="alert">{draft.error}</p>}
      {draft.usedAi === false && <p className="admin-muted">{RULE_DRAFT_NOTE}</p>}
      <MessageComposer label="Nội dung trả lời" submitLabel="Gửi trả lời" value={draft.text}
        onChange={draft.setText} onSubmit={send} busy={action.busy}
        hint="Khách nhận qua email và xem được trên trang Yêu cầu của tôi. Ghi chú nội bộ không gửi cho khách."
        extra={(
          <button type="button" className="btn btn-outline" onClick={() => void draft.generate()}
            disabled={draft.busy || action.busy}>
            {draft.busy ? "Đang soạn…" : DRAFT_TARGETS["service-request"].button}
          </button>
        )} />
    </section>
  );
}

function EmailLine({ message, busy, onResend }:
  { message: ServiceRequestMessage; busy: boolean; onResend: () => void }) {
  const note = emailNote(message.emailStatus);
  if (!note) return null;
  if (message.emailStatus !== EMAIL_FAILED) return <small className="admin-muted">{note}</small>;
  return (
    <div className="admin-inline sr-email-failed" role="status">
      <small className="admin-error-text">{note}</small>
      <button type="button" className="btn btn-outline btn-small" disabled={busy} onClick={onResend}>
        Gửi lại
      </button>
    </div>
  );
}
