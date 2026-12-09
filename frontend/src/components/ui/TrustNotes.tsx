import { cancelRuleText } from "@/lib/booking/hold";
import { Icon, type IconName } from "./Icon";

interface TrustNote {
  icon: IconName;
  title: string;
  text: string;
}

/**
 * Only what the booking system enforces (see AGENTS.md: tour hold, payment, cancellation). Hold minutes come from
 * the server (Booking:TourHoldMinutes), never typed; the deadline itself is shown once, beside the countdown.
 */
function notesFor(holdMinutes: number | null): TrustNote[] {
  return [
    { icon: "clock", title: "Giữ chỗ khi thanh toán",
      text: "Chỗ được trừ ngay khi tạo đơn và giữ trong lúc bạn thanh toán; quá giờ, chỗ tự nhả." },
    { icon: "lock", title: "Thanh toán an toàn",
      text: "Thanh toán qua VNPAY, SePay (môi trường thử nghiệm) hoặc mô phỏng. SàiHành không lưu thông tin thẻ." },
    { icon: "shield", title: "Hủy khi chưa xác nhận", text: cancelRuleText(holdMinutes) },
  ];
}

/** Reassurance block for the cart and payment pages; the cart has no order yet, so no hold minutes. */
export function TrustNotes({ compact = false, holdMinutes = null }: {
  compact?: boolean;
  holdMinutes?: number | null;
}) {
  const notes = notesFor(holdMinutes);
  return (
    <ul className={`ui-trust${compact ? " ui-trust--compact" : ""}`} aria-label="Cam kết khi đặt tour">
      {notes.map(note => (
        <li key={note.title}>
          <span className="ui-trust-icon" aria-hidden="true"><Icon name={note.icon} size={18} /></span>
          <span><b>{note.title}</b><small>{note.text}</small></span>
        </li>
      ))}
    </ul>
  );
}
