import type { MessageEmailStatus, MessageSender, ServiceRequestMessage } from "@/types/service-request";

/** Same limit as ServiceRequestLimits.MaxMessageLength on the server. */
export const MAX_MESSAGE_LENGTH = 2000;

export const STAFF: MessageSender = "staff";
export const CUSTOMER: MessageSender = "customer";
export const EMAIL_FAILED: MessageEmailStatus = "failed";

/** Who reads the thread: staff see names and email status, customers see "SàiHành" and "Bạn". */
export type ThreadViewer = "staff" | "customer";

/** Under the staff reply box: where the customer will read the reply. */
export function replyHint(hasAccount: boolean): string {
  return hasAccount
    ? "Khách nhận qua email và xem được trên trang Yêu cầu của tôi. Ghi chú nội bộ không gửi cho khách."
    : "Khách gửi khi chưa đăng nhập: chỉ nhận qua email. Ghi chú nội bộ không gửi cho khách.";
}

export function messageError(text: string): string | null {
  const length = text.trim().length;
  if (length === 0) return "Vui lòng nhập nội dung tin nhắn.";
  if (length > MAX_MESSAGE_LENGTH) return `Tin nhắn tối đa ${MAX_MESSAGE_LENGTH} ký tự.`;
  return null;
}

export function senderLabel(message: ServiceRequestMessage, viewer: ThreadViewer): string {
  if (message.sender === CUSTOMER) return viewer === "customer" ? "Bạn" : "Khách";
  if (viewer === "customer") return "SàiHành";
  return message.authorName ? `${message.authorName} (nhân viên)` : "Nhân viên";
}

const EMAIL_NOTES: Record<MessageEmailStatus, string> = {
  sent: "Đã gửi email",
  failed: "Chưa gửi được email",
  no_address: "Khách không có email, hãy gọi điện",
};

/** Staff-only line under a staff message; null for customer messages. */
export function emailNote(status: string | null): string | null {
  return status && status in EMAIL_NOTES ? EMAIL_NOTES[status as MessageEmailStatus] : null;
}
