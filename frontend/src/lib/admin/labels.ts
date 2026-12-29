/** Vietnamese labels of the admin codes (statuses, roles, scopes). Pure, tested in tests/admin.test.cjs. */
import type { BadgeTone } from "@/components/ui/Badge";
import type { StaffAssignment } from "@/types/admin";
import type { DepartureStatus, InclusionType, TourStatus } from "@/types/admin-catalog";

export const TOUR_STATUS: Record<TourStatus, { label: string; tone: BadgeTone }> = {
  draft: { label: "Bản nháp", tone: "neutral" },
  published: { label: "Đang bán", tone: "success" },
  paused: { label: "Đã ẩn", tone: "warning" },
  archived: { label: "Lưu trữ", tone: "neutral" },
};

/** Same words as DepartureRules.StatusLabels on the server. */
export const DEPARTURE_STATUS: Record<DepartureStatus, { label: string; tone: BadgeTone }> = {
  open: { label: "Mở bán", tone: "success" },
  closed: { label: "Chốt danh sách / Ngừng bán", tone: "warning" },
  guaranteed: { label: "Đảm bảo khởi hành", tone: "info" },
  in_progress: { label: "Đang đi", tone: "brand" },
  completed: { label: "Hoàn thành", tone: "neutral" },
  cancelled: { label: "Đã hủy", tone: "danger" },
};

export const INCLUSION_TYPES: { value: InclusionType; label: string }[] = [
  { value: "hotel", label: "Khách sạn" }, { value: "flight", label: "Vé máy bay" },
  { value: "transport", label: "Xe đưa đón" }, { value: "meal", label: "Bữa ăn" },
  { value: "guide", label: "Hướng dẫn viên" }, { value: "ticket", label: "Vé tham quan" },
  { value: "other", label: "Khác" },
];

/** 0 = Sunday, as in .NET's DayOfWeek and JavaScript's Date#getDay. Listed Monday first, Vietnamese style. */
export const WEEKDAYS: { value: number; label: string }[] = [
  { value: 1, label: "T2" }, { value: 2, label: "T3" }, { value: 3, label: "T4" }, { value: 4, label: "T5" },
  { value: 5, label: "T6" }, { value: 6, label: "T7" }, { value: 0, label: "CN" },
];

export const STAFF_ROLES = [
  { value: "STAFF", label: "Nhân viên" },
  { value: "BRANCH_MANAGER", label: "Quản lý chi nhánh" },
  { value: "ADMIN", label: "Quản trị viên" },
] as const;

export const STAFF_SCOPES = [
  { value: "branch", label: "Chi nhánh" },
  { value: "region", label: "Khu vực" },
  { value: "global", label: "Toàn quốc" },
] as const;

export const AUDIT_ENTITIES: { value: string; label: string }[] = [
  { value: "tour", label: "Tour" }, { value: "departure", label: "Lịch khởi hành" },
  { value: "booking", label: "Đơn đặt chỗ" }, { value: "service_request", label: "Yêu cầu dịch vụ" },
  { value: "staff_assignment", label: "Phân quyền" }, { value: "user", label: "Tài khoản" },
  { value: "hotel", label: "Khách sạn" }, { value: "flight_offer", label: "Vé máy bay" },
  { value: "promotion", label: "Mã giảm giá" }, { value: "forecast", label: "Dự báo số khách" },
];

/** AuditActions on the server, grouped the way the filter shows them. */
export const AUDIT_ACTIONS: { value: string; label: string }[] = [
  { value: "tour.create", label: "Tạo tour" }, { value: "tour.update", label: "Sửa tour" },
  { value: "tour.status", label: "Đổi trạng thái tour" }, { value: "tour.clone", label: "Nhân bản tour" },
  { value: "tour.images", label: "Sửa ảnh tour" }, { value: "tour.itinerary", label: "Sửa lịch trình" },
  { value: "tour.inclusions", label: "Sửa giá bao gồm" }, { value: "departure.create", label: "Tạo lịch" },
  { value: "departure.bulk_create", label: "Tạo lịch hàng loạt" }, { value: "departure.update", label: "Sửa lịch" },
  { value: "departure.status", label: "Đổi trạng thái lịch" },
  { value: "departure.manifest_view", label: "Xem danh sách đoàn" },
  { value: "departure.manifest_export", label: "Tải Excel danh sách đoàn" },
  { value: "booking.confirm", label: "Xác nhận đơn" },
  { value: "booking.reject", label: "Từ chối đơn" }, { value: "booking.complete", label: "Hoàn tất đơn" },
  { value: "booking.cancel", label: "Hủy đơn" }, { value: "booking.note", label: "Ghi chú đơn" },
  { value: "booking.refund", label: "Hoàn tiền" },
  { value: "booking.date_change", label: "Đổi ngày khởi hành" }, { value: "booking.invoice", label: "Hóa đơn VAT" },
  { value: "booking.check_in", label: "Check-in khách" },
  { value: "booking.check_in_undo", label: "Hoàn tác check-in" },
  { value: "booking.reminder_preview", label: "Gửi thử email nhắc khởi hành" },
  { value: "service_request.status", label: "Đổi trạng thái yêu cầu" },
  { value: "service_request.note", label: "Ghi chú yêu cầu" },
  { value: "service_request.assign", label: "Nhận/trả yêu cầu" },
  { value: "service_request.reply", label: "Trả lời khách" },
  { value: "service_request.reply_resend", label: "Gửi lại email trả lời" },
  { value: "staff.assign", label: "Gán vai trò" },
  { value: "staff.revoke", label: "Gỡ vai trò" }, { value: "user.lock", label: "Khóa tài khoản" },
  { value: "user.unlock", label: "Mở khóa tài khoản" },
  { value: "hotel.create", label: "Tạo khách sạn" }, { value: "hotel.update", label: "Sửa khách sạn" },
  { value: "hotel.room_type_create", label: "Thêm loại phòng" },
  { value: "hotel.room_type_update", label: "Sửa loại phòng" },
  { value: "hotel.offer_create", label: "Thêm giá phòng" }, { value: "hotel.offer_update", label: "Sửa giá phòng" },
  { value: "flight_offer.allotment", label: "Đổi quỹ ghế deal" },
  { value: "flight_offer.featured", label: "Ghim vé nổi bật" },
  { value: "flight_offer.status", label: "Bật/tắt báo giá vé" },
  { value: "promotion.create", label: "Tạo mã giảm giá" }, { value: "promotion.update", label: "Sửa mã giảm giá" },
  { value: "forecast.recompute", label: "Tính lại dự báo số khách" },
];

export function actionLabel(code: string): string {
  return AUDIT_ACTIONS.find(action => action.value === code)?.label ?? (code === "booking.created" ? "Tạo đơn" : code);
}

export function staffRoleLabel(code: string): string {
  return STAFF_ROLES.find(role => role.value === code)?.label ?? code;
}

/** "Chi nhánh TP.HCM", "Khu vực Miền Nam" or "Toàn quốc". */
export function assignmentScopeLabel(assignment: StaffAssignment): string {
  if (assignment.scope === "branch") return assignment.branchName ?? "Chi nhánh";
  if (assignment.scope === "region") return `Khu vực ${assignment.regionName ?? ""}`.trim();
  return "Toàn quốc";
}

export function entityLabel(type: string): string {
  return AUDIT_ENTITIES.find(entity => entity.value === type)?.label ?? type;
}
