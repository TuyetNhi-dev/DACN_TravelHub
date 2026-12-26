# Kế hoạch Đợt 6: thay đổi đơn tour sau khi đặt

> Kế hoạch viết 26/12/2026; phương án đã chốt và đang làm theo nhánh `fix/biz-6a-tour-snapshot` →
> `fix/biz-6b-partial-cancel` → `fix/biz-6c-date-change` (xem [report-biz-6.md](report-biz-6.md)). Ban đầu **chưa có code**. Viết sau Đợt 1–5 (`fix/biz-1-quick` … `fix/biz-5-refunds`), nên
> dùng được những gì đã có: `DepartureSales.OnSaleSql` (hạn chót nhận khách), `refunds.policy_amount` và
> `created_by_user_id` (Đợt 5), quy tắc người thứ hai cho khoản hoàn miễn/giảm phí, audit ghi cùng transaction.
> Đây là ba việc lớn; nên làm lần lượt, mỗi việc một nhánh và một migration.

Hiện trạng liên quan:
- Đơn tour: `bookings` (1) → `booking_items` (1 dòng, `quantity` = số chỗ, `price_snapshot` JSON) →
  `tour_booking_details` (`tour_departure_id`, `adult_count`, `child_count`, `infant_count`) →
  `booking_passengers` (từng khách). Giữ chỗ bằng `tour_departures.reserved_seats` (UPDATE có điều kiện).
- Snapshot đơn (`BookingSnapshot`): tiêu đề, phụ đề, ngày đi/về, dòng giá, điều kiện, `NonRefundable`. **Chưa**
  có lịch trình và bao gồm/không bao gồm: trang đơn và vé đọc `tour_itinerary_days`, `tour_inclusions` hiện tại.
- Vé: `tour_tickets` (1 vé/đơn, `version` ký vào QR; tăng `version` là QR cũ hết hiệu lực).
- Hủy cả đơn đã thanh toán: `CancellationPolicy` (bảng phí theo số ngày trước khởi hành), tạo `refunds`.

---

## 1. Lưu cố định chương trình tour vào snapshot đơn

> ✅ **Đã làm (6a, `fix/biz-6a-tour-snapshot`).** Không cần migration: chương trình nằm trong JSON
> `booking_items.price_snapshot` (trường `program`); đơn cũ không có trường này thì đọc chương trình hiện hành, cờ
> `isCurrent`. Không thêm cột ảo `snapshot_version`. Trang đơn (khách, admin), trang vé và email nhắc khởi hành đọc
> từ đơn.

**Mục tiêu:** sửa lịch trình hay bao gồm/không bao gồm của tour sau khi khách đã đặt không làm đổi nội dung khách
đã đồng ý. Trang đơn, vé và email đọc từ snapshot.

**DB (migration 029):** không thêm bảng. Mở rộng JSON `booking_items.price_snapshot` (cột đã có, kiểu JSON):
- `itinerary`: `[{ dayNumber, title, description }]` chép từ `tour_itinerary_days` lúc đặt.
- `inclusions`: `{ included: [..], excluded: [..] }` chép từ `tour_inclusions`.
- `snapshotVersion: 2` để phân biệt đơn cũ.
Migration chỉ ghi chú (không cần ALTER); nếu muốn tra cứu nhanh thì thêm cột ảo `snapshot_version`
(`GENERATED ALWAYS AS (price_snapshot->>'$.snapshotVersion')`). Không chép ngược cho đơn cũ: đơn cũ giữ snapshot
cũ (giống Đợt 1 với điều kiện đơn).

**Backend:**
- `BookingSnapshots.Tour(...)` nhận thêm lịch trình và bao gồm (đọc trong cùng `BookingWriteSession` lúc tạo đơn,
  sau khi đã giữ chỗ, để cùng transaction).
- `BookingSnapshotReader`: đọc thêm hai trường, thiếu thì `null`.
- `BookingDetailDto` thêm `Itinerary`, `Inclusions` (null với đơn cũ).
- Trang vé (`TicketService`) và email nhắc khởi hành dùng snapshot; đơn cũ (null) rơi về dữ liệu tour hiện tại kèm
  ghi chú "theo chương trình hiện hành".
- Giới hạn kích thước: lịch trình tối đa 30 ngày × 2.000 ký tự, đã bị giới hạn khi nhập ở admin; kiểm lại để
  snapshot không vượt kích thước JSON hợp lý (≤ 64 KB).

**Giao diện:** trang đơn (`CustomerBookingPage`) và trang vé hiện lịch trình, bao gồm/không bao gồm từ đơn; admin
xem đơn cũng vậy. Đơn cũ: hiện dữ liệu hiện hành kèm nhãn.

**Trường hợp biên:** tour bị sửa giữa lúc khách đang đặt (đọc trong transaction đặt chỗ nên nhất quán với lúc
tạo); tour không có lịch trình (mảng rỗng, không phải null); đơn cũ; nội dung có ký tự HTML (email đã escape).

**Test:**
- Unit: `BookingSnapshots.Tour` chép đủ lịch trình/bao gồm; reader đọc snapshot v1 (không có trường mới) và v2.
- DB: đặt tour → sửa lịch trình tour trong admin → trang đơn vẫn trả lịch trình cũ.
- Frontend: decoder nhận `itinerary`/`inclusions` null và có dữ liệu; trang đơn hiện nhãn với đơn cũ.

---

## 2. Hủy bớt khách trong đơn tour đã thanh toán

> ✅ **Đã làm (6b, `fix/biz-6b-partial-cancel`), theo phương án chốt: chỉ nhân viên** (quản lý chi nhánh bán / ADMIN),
> không có API cho khách. Migration 029 (`booking_passengers.cancelled_at`, `cancelled_by_user_id`; bảng
> `booking_changes`). Không thêm `bookings.current_total`: `total` vẫn là số đã thu, lịch sử thay đổi và khoản hoàn cho
> biết phần trả lại. Trang đơn của khách hiện "Lịch sử thay đổi"; vé, danh sách đoàn, check-in bỏ khách đã hủy.

**Mục tiêu:** khách (hoặc nhân viên) bỏ một số khách khỏi đơn đã thanh toán: trả chỗ, tính phí theo bảng phí trên
phần bị hủy, tạo khoản hoàn, cấp lại vé.

**DB (migration 030):**
- `booking_passengers.cancelled_at DATETIME(6) NULL`, `cancelled_by_user_id BIGINT UNSIGNED NULL` (khách bị hủy
  vẫn giữ dòng để đối soát; check-in và danh sách đoàn bỏ qua khách đã hủy).
- `booking_changes` (lịch sử thay đổi đơn): `id`, `booking_id`, `change_type ENUM('partial_cancel','date_change')`,
  `seats_delta`, `amount_delta` (âm = hoàn, dương = thu thêm), `fee_amount`, `refund_id NULL`,
  `created_by_user_id NULL`, `created_at`. Dùng chung cho việc 3.
- Không đổi `bookings.total` đã thu; tổng mới hiển thị = `total − Σ hoàn`. Nếu cần "tổng hiện tại" thì thêm cột
  `bookings.current_total` cập nhật trong cùng transaction.

**Quy tắc (thuần, `PartialCancelRules`):**
- Phải còn ≥ 1 người lớn sau khi hủy; em bé ≤ người lớn còn lại (quy tắc hiện có).
- Phần bị hủy = giá của các khách bị hủy theo dòng giá snapshot (người lớn/trẻ em/em bé), trừ phần giảm giá phân
  bổ theo tỷ lệ (mã giảm giá áp trên cả đơn).
- Phí = `CancellationPolicy.Quote(phần bị hủy, ngày đi, hôm nay, nonRefundable)`: cùng bảng phí như hủy cả đơn.
- Chỉ trước ngày khởi hành; lịch `in_progress`/`completed`/`cancelled` thì 409.

**Backend (transaction, theo thứ tự khóa hiện có: lịch trước, đơn sau):**
1. Khóa đơn (`LockItemAsync`), kiểm trạng thái `confirmed`, kiểm khách thuộc đơn và chưa hủy.
2. `UPDATE booking_passengers SET cancelled_at = … WHERE id IN (...) AND cancelled_at IS NULL` (compare-and-set,
   số dòng phải bằng số khách yêu cầu).
3. `UPDATE tour_booking_details` giảm `adult_count`/`child_count`/`infant_count`; `booking_items.quantity` giảm.
4. `ReleaseSeatsAsync(departureId, số chỗ)` (đã có, có điều kiện `reserved_seats >= @seats`).
5. `InsertRefundAsync(..., amount = phần bị hủy − phí, policyAmount = cùng số đó, createdBy)`: đúng bảng phí nên
   không cần người thứ hai; nhân viên chọn hoàn nhiều hơn thì `policyAmount` < `amount` và áp quy tắc Đợt 5.
   Kiểm tổng hoàn ≤ số đã thu (đã có trong Đợt 5 cho "tạo lại", dùng chung hàm).
6. Ghi `booking_changes`, audit, rồi tăng `tour_tickets.version` (vé cũ hết hiệu lực, QR mới chỉ còn khách
   chưa hủy).
7. Sau commit: email "Đã hủy N khách" kèm số tiền hoàn và link vé mới.

**API:** `POST /api/bookings/{id}/passengers/cancel` (khách: `{ passengerIds, expectedRefund }`, giống hủy cả đơn
có `expectedRefund` để chặn phí đổi giữa chừng → 409 `cancellation_quote_changed`);
`POST /api/admin/bookings/{id}/passengers/cancel` (nhân viên, có thể đặt `refundAmount` và `reason`).
`GET .../passengers/cancel-quote?passengerIds=…` trả báo giá.

**Giao diện:** trang đơn có "Hủy bớt khách": chọn khách, xem phí và số hoàn, xác nhận. Admin tương tự trong trang
đơn. Danh sách đoàn và check-in ẩn khách đã hủy.

**Trường hợp biên:** hủy hết khách (chuyển sang hủy cả đơn, không cho ở đây); hủy người lớn duy nhất có em bé đi
kèm (400); hai yêu cầu cùng lúc hủy cùng khách (compare-and-set ở bước 2: một bên 409); đơn có mã giảm giá có
`min_order_total` (không thu hồi mã, chỉ phân bổ giảm giá); khách đã check-in (409); lịch giá ưu đãi
(`is_non_refundable`: phí 100%, vẫn trả chỗ); đơn đặt hộ (email tới cả người liên hệ, như hiện nay).

**Test:**
- Unit: chia giá và phân bổ giảm giá; phí theo bậc trên phần bị hủy; ràng buộc người lớn/em bé.
- DB: hủy 1/3 khách → `reserved_seats` giảm đúng 1, có 1 khoản hoàn đúng số, vé `version` tăng; hai yêu cầu song
  song chỉ một thành công; tổng hoàn không vượt số đã thu.
- Frontend: báo giá hiển thị đúng; nút bị khóa khi chỉ còn 1 người lớn.

---

## 3. Đổi ngày khởi hành cùng tour

> ✅ **Đã làm (6c, `fix/biz-6c-date-change`), theo phương án chốt:** chỉ nhân viên; chỉ sang lịch cùng tour có giá
> (cùng số khách, cùng tỷ lệ giảm giá) **không cao hơn** số còn đã trả, lịch đắt hơn trả 409 "Lịch này giá cao hơn:
> vui lòng hủy và đặt lại"; **không** có thanh toán bổ sung, **không** thêm `payments.purpose`. Phí
> `Booking:DateChangeTiers` (mặc định ≥ 15 ngày 0%, 7–14 ngày 10% trên số đã trả, < 7 ngày 409). Số hoàn = số còn đã
> trả − giá mới − phí (≥ 0), `policy_amount` = số này. Migration 030 thêm `booking_changes.from_departure_id`,
> `to_departure_id` (thay cho migration 031 dự kiến).

**Mục tiêu:** chuyển cả đơn đã thanh toán sang lịch khác của **cùng tour**: giữ chỗ lịch mới, trả chỗ lịch cũ, xử
lý chênh lệch giá, thu phí đổi theo cấu hình, cấp lại vé.

**DB (migration 031):** dùng `booking_changes` (việc 2) với `change_type = 'date_change'`, thêm
`from_departure_id`, `to_departure_id`. Khoản thu thêm cần bảng thanh toán bổ sung: dùng `payments` hiện có với
`purpose ENUM('booking','change') DEFAULT 'booking'` và `booking_change_id NULL`.

**Cấu hình:** `Booking:DateChangeFeePercent` (mặc định 0) hoặc bảng phí đổi riêng theo số ngày
(`Booking:DateChangeTiers`), giống `CancellationTiers`. Đổi trong vòng N ngày trước khởi hành thì không cho
(dùng `sales_close_days` của lịch **mới** và quy tắc riêng cho lịch cũ).

**Quy tắc (thuần, `DateChangeRules`):** lịch mới cùng `tour_id`, đang bán (`DepartureSales.IsOnSale`), đủ chỗ cho
số người lớn + trẻ em, nhận em bé nếu đơn có em bé; chênh lệch = giá mới (theo dòng giá lịch mới, cùng số khách,
cùng mã giảm giá nếu còn hiệu lực) − số đã trả; phí đổi tính trên giá cũ.

**Backend (một transaction):**
1. **Khóa hai lịch theo thứ tự id tăng dần** (`SELECT … FROM tour_departures WHERE id IN (a, b) ORDER BY id FOR
   UPDATE`), rồi mới khóa đơn, để hai yêu cầu đổi ngược chiều (A→B và B→A) không deadlock; vẫn bắt lỗi deadlock
   (1213) → 409 "thử lại" như `DepartureCancellation`.
2. Kiểm điều kiện; `UPDATE` lịch mới `reserved_seats + n` có điều kiện (giống giữ chỗ, dùng `OnSaleSql`);
   `ReleaseSeatsAsync` lịch cũ.
3. `UPDATE tour_booking_details SET tour_departure_id = @new WHERE booking_item_id = @item AND
   tour_departure_id = @old` (compare-and-set).
4. Snapshot: ngày đi/về và dòng giá mới; giữ lịch trình đã lưu (việc 1) trừ khi nhân viên chọn cập nhật.
5. Chênh lệch:
   - Âm (lịch mới rẻ hơn): tạo `refunds` (`policyAmount` = số hoàn theo quy tắc), như hủy bớt.
   - Dương: đơn chuyển trạng thái "chờ thu thêm"? **Đề xuất đơn giản hơn:** chỉ cho đổi sang lịch giá **không cao
     hơn**, hoặc thu thêm bằng thanh toán bổ sung trước khi đổi (giữ chỗ lịch mới N phút như giữ chỗ tour, thanh
     toán xong mới hoàn tất đổi). Chọn phương án khi duyệt kế hoạch.
6. Tăng `tour_tickets.version`; ghi `booking_changes`, audit.
7. Sau commit: email "Đã đổi ngày khởi hành" kèm ngày mới, điểm/giờ tập trung mới, chênh lệch, link vé.

**API:** `GET /api/bookings/{id}/date-change/options` (lịch cùng tour còn bán, kèm chênh lệch và phí);
`POST /api/bookings/{id}/date-change` (`{ departureId, expectedDifference }`, 409 nếu báo giá đã đổi);
bản admin tương tự, nhân viên được miễn phí đổi (áp quy tắc người thứ hai nếu có khoản hoàn miễn/giảm).

**Giao diện:** trang đơn "Đổi ngày": danh sách lịch (ngày, chỗ còn, chênh lệch, phí), xác nhận; admin trong trang
đơn.

**Trường hợp biên:** lịch mới hết chỗ đúng lúc xác nhận (UPDATE có điều kiện → 409, gợi ý lịch gần như hiện có);
đổi sang chính lịch cũ (400); lịch cũ đã `closed`/`guaranteed` (vẫn cho đổi đi, trả chỗ); lịch mới qua hạn chót
nhận khách (409); khách đã check-in (409); đơn có hủy bớt trước đó (dùng số khách hiện tại); mã giảm giá hết hạn
giữa chừng (giữ giảm giá đã áp, không áp lại).

**Test:**
- Unit: chênh lệch và phí đổi; lịch hợp lệ (cùng tour, đang bán, đủ chỗ, em bé).
- DB: đổi A→B: `reserved_seats` A giảm, B tăng đúng số; vé `version` tăng; hai yêu cầu A→B và B→A chạy song song
  không deadlock treo (một thành công hoặc cả hai, không lệch số chỗ); lịch mới còn 1 chỗ và hai đơn cùng đổi vào
  → đúng một đơn thành công.
- Frontend: danh sách lịch, báo giá chênh lệch, khóa nút khi không có lịch.

---

## Thứ tự đề xuất và ước lượng

1. Snapshot chương trình tour (nhỏ, không đổi luồng tiền): 0,5–1 ngày.
2. Hủy bớt khách (dùng `booking_changes`, khoản hoàn Đợt 5): 1,5–2 ngày.
3. Đổi ngày (phức tạp nhất: khóa hai lịch, thu thêm): 2–3 ngày, cần chốt phương án thu thêm trước.

Cần quyết trước khi code: phương án thu thêm khi đổi sang lịch đắt hơn; phí đổi ngày (một mức % hay bảng theo
ngày); khách có được tự hủy bớt/đổi ngày trên web hay chỉ nhân viên làm.
