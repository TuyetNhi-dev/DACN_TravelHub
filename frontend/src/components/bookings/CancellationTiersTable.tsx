"use client";

import { useResource } from "@/hooks/useResource";
import { cancellationTierRows } from "@/lib/booking/cancellation";
import { getCancellationTiers } from "@/services/bookings";

/** The fee table the server charges when a paid tour is cancelled (Booking:CancellationTiers). */
export function CancellationTiersTable() {
  const { state, retry } = useResource("cancellation-tiers", getCancellationTiers);
  if (state.status === "loading") return <p role="status">Đang tải bảng phí hủy…</p>;
  if (state.status === "error") {
    return (
      <p className="sh-error" role="alert">
        Chưa tải được bảng phí hủy. <button type="button" className="btn btn-ghost" onClick={retry}>Thử lại</button>
      </p>
    );
  }
  return (
    <div className="sh-table-wrap">
    <table className="sh-table sh-table--compact">
      <caption>Phí hủy tour, tính trên giá trị tour (tổng tiền đơn)</caption>
      <thead><tr><th scope="col">Thời điểm hủy</th><th scope="col">Phí hủy</th></tr></thead>
      <tbody>
        {cancellationTierRows(state.data).map(row => (
          <tr key={row.when}><td>{row.when}</td><td>{row.fee}</td></tr>
        ))}
      </tbody>
    </table>
    </div>
  );
}
