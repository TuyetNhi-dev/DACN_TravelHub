"use client";

import { useDateChange } from "@/hooks/useDateChange";
import { dateChangeLock, type DateChangeOption } from "@/lib/admin/date-change";
import { formatCurrency, formatDate, vietnamToday } from "@/lib/format";
import type { BookingDetail } from "@/types/booking";

/**
 * "Đổi ngày khởi hành" on a paid tour order (branch managers, admins): only to a departure of the same tour costing
 * the same or less; dearer or unavailable ones stay greyed out with the reason. Seats move and a new ticket is issued.
 */
export function DateChangePanel({ booking, onChanged }: {
  booking: BookingDetail; onChanged: (booking: BookingDetail) => void;
}) {
  const state = useDateChange(booking, onChanged);
  const lock = dateChangeLock(booking, vietnamToday());
  return (
    <section className="adm-panel" aria-labelledby="date-change-title">
      <h2 id="date-change-title">Đổi ngày khởi hành</h2>
      {lock && <p className="adm-note" role="note">{lock}</p>}
      {state.options === null ? (
        <button type="button" className="btn btn-outline" disabled={lock !== null || state.busy}
          onClick={state.open}>
          {state.busy ? "Đang tải…" : "Đổi ngày"}
        </button>
      ) : (
        <OptionList options={state.options} busy={state.busy} onChoose={state.choose} onClose={state.close} />
      )}
      {state.error && <p className="sh-error" role="alert">{state.error}</p>}
    </section>
  );
}

function OptionList({ options, busy, onChoose, onClose }: {
  options: DateChangeOption[]; busy: boolean; onChoose: (option: DateChangeOption) => void; onClose: () => void;
}) {
  return (
    <>
      {options.length === 0 && <p className="adm-note">Tour chưa có lịch nào khác sắp tới.</p>}
      <ul className="adm-date-options">
        {options.map(option => (
          <li key={option.departureId} className={option.allowed ? undefined : "is-unavailable"}>
            <strong>{formatDate(option.departureDate)}</strong> – {formatDate(option.returnDate)} · từ{" "}
            {option.departureFrom} · còn {option.seatsLeft} chỗ
            <small>
              Giá mới {formatCurrency(option.newPrice)} · phí đổi {option.feePercent}% ({formatCurrency(option.fee)})
              {" "}· hoàn {formatCurrency(option.refund)}
            </small>
            {option.refusal ? <small className="adm-warn">{option.refusal}</small> : (
              <button type="button" className="btn btn-primary btn-small" disabled={busy}
                onClick={() => onChoose(option)}>
                {busy ? "Đang đổi…" : "Chọn lịch này"}
              </button>
            )}
          </li>
        ))}
      </ul>
      <button type="button" className="btn btn-ghost btn-small" onClick={onClose}>Đóng</button>
    </>
  );
}
