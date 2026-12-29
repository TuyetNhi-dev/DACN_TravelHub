import type { ReactNode } from "react";
import { formatDateTime } from "@/lib/format";
import { CUSTOMER, senderLabel, type ThreadViewer } from "@/lib/service-request-messages";
import type { ServiceRequestMessage } from "@/types/service-request";

interface MessageThreadProps {
  messages: ServiceRequestMessage[];
  viewer: ThreadViewer;
  /** Extra line under a message (staff: email status and "Gửi lại"). */
  footer?: (message: ServiceRequestMessage) => ReactNode;
}

/** The conversation, oldest first. Bodies are rendered as text, so markup a sender typed never runs. */
export function MessageThread({ messages, viewer, footer }: MessageThreadProps) {
  if (messages.length === 0) return <p className="admin-muted">Chưa có tin nhắn nào.</p>;
  return (
    <ol className="sr-thread" aria-label="Lịch sử trao đổi">
      {messages.map(message => {
        const fromCustomer = message.sender === CUSTOMER;
        return (
          <li key={message.id} className={fromCustomer ? "sr-msg sr-msg--customer" : "sr-msg sr-msg--staff"}>
            <div className="admin-note-meta">
              <b>{senderLabel(message, viewer)}</b>
              <time dateTime={message.createdAt}>{formatDateTime(message.createdAt)}</time>
            </div>
            <p>{message.body}</p>
            {footer?.(message)}
          </li>
        );
      })}
    </ol>
  );
}
