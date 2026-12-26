import { formatDateTime } from "@/lib/format";
import type { BookingChange } from "@/types/booking";

/** "Lịch sử thay đổi": partial cancellations and date changes made by SàiHành after booking. */
export function ChangeHistory({ changes }: { changes: BookingChange[] }) {
  if (changes.length === 0) return null;
  return (
    <section className="sh-panel" aria-labelledby="change-history-title">
      <h2 id="change-history-title">Lịch sử thay đổi</h2>
      <ul>
        {changes.map(change => (
          <li key={`${change.at}-${change.summary}`}>
            <small>{formatDateTime(change.at)}</small> {change.summary}
          </li>
        ))}
      </ul>
    </section>
  );
}
