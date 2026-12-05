import Link from "next/link";
import { CancellationTiersTable } from "@/components/bookings/CancellationTiersTable";

/** Booking rules the system enforces, with the fee table the server charges on cancellation. */
export function TourBookingNotes() {
  return (
    <section>
      <h2>Lưu ý khi đặt tour</h2>
      <ul>
        <li>Chỗ được giữ ngay khi đặt thành công; nhân viên liên hệ xác nhận trong giờ làm việc.</li>
        <li>Đơn chưa thanh toán: tự hủy miễn phí trước ngày khởi hành.</li>
        <li>
          Đơn đã thanh toán: tự hủy trên website đến hết ngày trước ngày khởi hành, phí theo bảng dưới đây. Lịch ghi
          {" "}&quot;Giá ưu đãi&quot; vẫn hủy được nhưng không được hoàn tiền.
        </li>
        <li>Giá trẻ em áp dụng theo từng lịch; nếu lịch chưa có giá trẻ em, áp dụng giá người lớn.</li>
        <li>Em bé dưới 2 tuổi không chiếm chỗ, cần ngày sinh khi đặt; chỉ nhận ở lịch có giá em bé.</li>
      </ul>
      <CancellationTiersTable />
      <p><Link href="/huy-va-hoan-tien">Chính sách hủy và hoàn tiền đầy đủ</Link></p>
    </section>
  );
}
