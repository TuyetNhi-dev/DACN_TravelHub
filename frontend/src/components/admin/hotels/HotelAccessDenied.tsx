import { ErrorState } from "@/components/ui/StateMessage";
import { ApiError } from "@/lib/api-client";
import { HOTEL_LIST_HREF } from "@/lib/admin/hotels";

const FORBIDDEN = 403;

/** Same rule as the API: hotels belong to no branch, so only a nationwide scope reaches them. */
export function HotelAccessDenied({ action }: { action: "xem" | "thêm" }) {
  const message = action === "xem"
    ? "Chỉ nhân viên phạm vi toàn quốc được xem khách sạn."
    : "Chỉ quản lý hoặc quản trị viên phạm vi toàn quốc được thêm khách sạn.";
  return <ErrorState error={new ApiError(message, FORBIDDEN)}
    {...(action === "thêm" ? { backHref: HOTEL_LIST_HREF, backLabel: "Danh sách khách sạn" } : {})} />;
}
