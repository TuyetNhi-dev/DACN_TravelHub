import type { BadgeTone } from "@/components/ui/Badge";
import type { BookingItemStatus } from "@/types/booking";

export interface DepartureStatusLabel {
  text: string;
  tone: BadgeTone;
}

const LABELS: Record<string, DepartureStatusLabel> = {
  guaranteed: { text: "Đảm bảo khởi hành", tone: "success" },
  in_progress: { text: "Đang diễn ra", tone: "info" },
  completed: { text: "Chuyến đi đã hoàn tất", tone: "neutral" },
};

// Only travellers on the trip see where it stands: a cancelled order must not read "Đảm bảo khởi hành".
const TRAVELLING: readonly BookingItemStatus[] = ["confirmed", "completed"];

/**
 * The tour departure's state as the customer sees it on "Đơn của tôi" and the order page; null when there is
 * nothing to say (open or closed departures, hotels and flights, orders not confirmed).
 */
export function departureStatusLabel(departureStatus: string | null,
  itemStatus: BookingItemStatus): DepartureStatusLabel | null {
  if (departureStatus === null || !TRAVELLING.includes(itemStatus)) return null;
  return LABELS[departureStatus] ?? null;
}
