# Báo cáo Đợt 6: thay đổi đơn tour sau khi đặt

Chạy 26/12/2026, theo [plan-biz-6.md](plan-biz-6.md) với phương án đã chốt: đổi ngày chỉ sang lịch giá không cao hơn,
bảng phí đổi 0% / 10% / không cho đổi, và chỉ nhân viên được thao tác. Chưa push, chưa tạo PR.

**Kết quả: cả 6a, 6b, 6c đều xong và đã commit.** Lần chạy đầu, 6c dừng vì test DB sửa 2 lần còn đỏ. Lần làm tiếp
(26/12/2026), hai test đó được sửa theo chỉ dẫn, 6c xanh hết và đã commit (xem mục 6c).

Nhánh: `fix/biz-5-refunds` → `fix/biz-6a-tour-snapshot` (`4cf3c74`) → `fix/biz-6b-partial-cancel` (`a8037ac`) →
`fix/biz-6c-date-change` (`1e6ac99`). Merge `fix/biz-6c-date-change` là có đủ Đợt 1–6.

**Test DB** chạy trên `saihanh_public` (`SAIHANH_DB_TESTS=1`, `Database__Name=saihanh_public`), không chạy trên
`saihanh_db`. Email trong test đi qua bộ gửi giả, không gửi thật.

## Tổng hợp kiểm tra

| Việc | Commit | `dotnet test` | Test DB | `npm test` | `lint` | `tsc` |
|---|---|---|---|---|---|---|
| 6a | `4cf3c74` | 1020 qua, 17 bỏ qua | 20/20 | 375 qua | 0 / 0 | sạch |
| 6b | `a8037ac` | 1038 qua, 18 bỏ qua | 21/21 | 378 qua | 0 / 0 | sạch |
| 6c | `1e6ac99` | 1057 qua, 23 bỏ qua | 26/26 | 381 qua | 0 / 0 | sạch |

Số "bỏ qua" là các test DB khi không bật `SAIHANH_DB_TESTS`.

## Migration và sao lưu

Mỗi migration đều sao lưu cả hai DB ra `.local/` trước khi áp, rồi áp lên cả `saihanh_db` và `saihanh_public`.

| Migration | Việc | Nội dung | Sao lưu trước khi áp |
|---|---|---|---|
| (không có) | 6a | Chương trình tour nằm trong JSON `booking_items.price_snapshot` (trường `program`), không cần ALTER | — |
| 029 | 6b | `booking_passengers.cancelled_at`, `cancelled_by_user_id`; bảng `booking_changes` | `.local/saihanh_db_before_029_20261226-095115.sql`, `.local/saihanh_public_before_029_20261226-095115.sql` |
| 030 | 6c | `booking_changes.from_departure_id`, `to_departure_id` (khóa ngoại tới `tour_departures`) | `.local/saihanh_db_before_030_20261226-100137.sql`, `.local/saihanh_public_before_030_20261226-100137.sql` |

Trước lần chạy test DB cuối của 6c, sao lưu thêm `.local/saihanh_public_before_6c_tests_*.sql`.

**Dọn dữ liệu test của 6c trong `saihanh_public`:**
- Ở hai lần chạy đầu, helper của test đọc sai id lịch tạm vừa tạo, nên không dọn được 19 lịch tạm (id 884–903,
  tour 67, chưa ai giữ chỗ).
- Đã kiểm tra không còn đơn, hành khách hay `booking_changes` nào trỏ tới chúng.
- Sao lưu `.local/saihanh_public_before_6c_cleanup_20261226-100811.sql`, rồi xóa đúng 19 dòng đó.
- `saihanh_db` không bị đụng tới.

---

## 6a: lưu cố định chương trình tour vào snapshot đơn (`fix/biz-6a-tour-snapshot`, `4cf3c74`)

**Đã làm:**
- Lúc đặt tour, trong cùng transaction giữ chỗ, lịch trình và "bao gồm / không bao gồm" được chép vào snapshot đơn.
- Trang đơn (khách và admin), trang vé và email nhắc khởi hành đọc chương trình từ đơn.
- Đơn cũ chưa có chương trình trong snapshot thì đọc tour hiện tại, cờ `isCurrent`, kèm ghi chú "Chương trình hiện
  hành: …".

**File chính:**
- Backend: `Features/Bookings/TourProgram.cs` (mới), `BookingSnapshots.cs`, `BookingDtos.cs`, `BookingRepository.cs`,
  `BookingMapper.cs`, `BookingService.cs`, `BookingWriteSession.cs`, `BookingEmail.cs`, `Tickets/TicketService.cs`,
  `TicketDtos.cs`.
- Frontend: `lib/booking/tour-program.ts`, `components/bookings/TourProgramSection.tsx`, `BookingDetailView.tsx`,
  `TicketPage.tsx`, `services/bookings.ts`, `services/tickets.ts`, `types/booking.ts`, `types/ticket.ts`,
  `styles/booking.css`.

**Test thêm:**
- `BookingSnapshotTests`: chép chương trình vào snapshot, đọc snapshot cũ, ưu tiên bản đã lưu, nội dung email.
- `TourProgramDatabaseTests`: **sửa lịch trình tour sau khi đặt → đơn vẫn hiện bản lúc đặt**; đơn cũ đọc bản hiện
  hành.
- Frontend `tour-program`.

**Kiểm tra tay:**
- Đặt một tour, sửa lịch trình tour đó trong admin, mở trang đơn và trang vé: vẫn là bản cũ.
- Mở một đơn đặt trước hôm nay: thấy ghi chú "Chương trình hiện hành".

## 6b: hủy bớt khách trong đơn tour đã thanh toán (`fix/biz-6b-partial-cancel`, `a8037ac`)

**Đã làm (chỉ nhân viên: quản lý chi nhánh bán / ADMIN):**
- Báo giá theo bảng phí trên phần bị hủy: giá các khách bị hủy lấy từ dòng giá của đơn, trừ phần giảm giá phân bổ
  theo tỷ lệ.
- Nhân viên chọn khách cần hủy, nhập lý do và số hoàn. Số hoàn ≥ mức theo bảng phí; nâng lên (miễn/giảm phí) thì áp
  quy tắc người thứ hai của Đợt 5.
- Một transaction, bước nào cũng compare-and-set:
  - đánh dấu khách đã hủy;
  - giảm số khách, `quantity` và dòng giá trong snapshot;
  - trả chỗ;
  - tạo khoản hoàn (khóa dòng thanh toán, tổng hoàn ≤ số đã thu);
  - tăng `version` vé (QR cũ hết hiệu lực);
  - ghi `booking_changes` và audit.
- Email cho khách sau commit.
- Không cho: hủy hết khách (phải dùng "Hủy đơn đã thanh toán"), hủy khách đã check-in, đơn không còn người lớn, em bé
  nhiều hơn người lớn.
- Khách đã hủy không còn hiện ở trang đơn, vé, danh sách đoàn, check-in. Trang đơn của khách có "Lịch sử thay đổi".
- Route mới: `GET /api/admin/bookings/{id}/partial-cancel/quote`, `POST /api/admin/bookings/{id}/partial-cancel`. Đã
  thêm trường hợp vào `AdminEndpointAuthorizationTests`.

**File chính:**
- Backend: `Admin/Bookings/PartialCancelRules.cs`, `PartialCancellationService.cs`,
  `Bookings/BookingWriteSession.Changes.cs` (mới), `BookingPricing.cs` (hằng nhãn dòng giá), `BookingRows.cs`,
  `BookingRepository.cs`, `BookingDtos.cs`, `BookingEmail.cs`, `BookingEmailNotifier.cs`, `Tickets/TicketRepository.cs`,
  `ManifestRepository.cs`, `CheckInRepository.cs`, `AdminEndpoints.cs`, `ServiceRegistration.cs`.
- Frontend: `lib/admin/partial-cancel.ts`, `hooks/usePartialCancel.ts`, `components/admin/PartialCancelPanel.tsx`,
  `components/bookings/ChangeHistory.tsx`, `AdminBookingPage.tsx`, `services/admin.ts`, `services/bookings.ts`, các
  type.

**Test thêm:**
- `PartialCancelTests`: giá phần bị hủy, phân bổ giảm giá, em bé không chiếm chỗ, còn 1 người lớn, không hủy hết,
  khách đã check-in, email.
- `PartialCancelDatabaseTests`:
  - hủy 1 trẻ em → trả đúng 1 chỗ, 1 khoản hoàn, vé `version` 2, 1 dòng lịch sử;
  - khách đã check-in → 409;
  - hai nhân viên cùng hủy một khách → đúng 1 thành công.
- Frontend `partial-cancel`.

Trong lúc làm có một lần đỏ: chính test viết sai kỳ vọng (vừa đòi còn dòng trẻ em số lượng 0, vừa đòi không còn dòng
trẻ em). Đã sửa test, xanh ngay lần đó.

**Kiểm tra tay:** trang đơn admin của một đơn tour đã thanh toán:
- chọn 1 khách → "Xem phí và số tiền hoàn" → nhập lý do → hủy;
- xem vé mới;
- trang đơn của khách có "Lịch sử thay đổi";
- danh sách đoàn và check-in không còn khách đó.

## 6c: đổi ngày khởi hành cùng tour (`fix/biz-6c-date-change`, `1e6ac99`)

**Đã làm (chỉ nhân viên: quản lý chi nhánh bán / ADMIN), theo phương án chốt:**
- **Chỉ đổi sang lịch cùng tour có giá không cao hơn số còn đã trả**, tính theo cùng số khách và cùng tỷ lệ giảm
  giá. Lịch đắt hơn → 409 "Lịch này giá cao hơn: vui lòng hủy và đặt lại". Không có thanh toán bổ sung, không thêm
  `payments.purpose`.
- **Phí đổi** theo `Booking:DateChangeTiers` (mặc định ≥ 15 ngày 0%, 7–14 ngày 10% trên số đã trả; dưới 7 ngày 409).
  Lịch mới phải còn trong hạn bán (`OnSaleSql`).
- **Số hoàn** = số còn đã trả − giá mới − phí, không âm. Có thì tạo khoản hoàn với `policy_amount` = số này; nhân
  viên nâng lên thì áp quy tắc người thứ hai.
- **Một transaction:**
  - đọc lịch hiện tại không khóa → **khóa hai lịch theo id tăng dần** → khóa đơn → kiểm lại;
  - giữ chỗ lịch mới bằng UPDATE có điều kiện, trả chỗ lịch cũ;
  - compare-and-set `tour_booking_details`;
  - snapshot mới (ngày, dòng giá; giữ chương trình đã lưu ở 6a);
  - khoản hoàn, tăng `version` vé, `booking_changes` (lịch cũ/mới), audit `booking.date_change`.
- Bắt deadlock 1213 → 409. Email "Đã đổi ngày khởi hành" (ngày mới, điểm/giờ tập trung, số hoàn, link vé mới) sau
  commit.
- **Admin:** trong trang đơn, nút "Đổi ngày" mở danh sách lịch cùng tour (ngày, nơi đi, chỗ còn, giá mới, phí, số
  hoàn).
  - Lịch không chọn được hiện mờ kèm lý do: giá cao hơn, ngừng nhận khách, không đủ chỗ, không nhận em bé.
  - Còn dưới 7 ngày thì nút khóa, kèm giải thích.
  - Xác nhận gửi `expectedRefund`; gặp 409 thì tải lại danh sách để thấy báo giá mới.
- **Khách:** trang đơn hiện "Đổi ngày khởi hành từ … sang …" trong "Lịch sử thay đổi" (dùng chung với 6b); trang vé
  cho QR mới.
- Route mới: `GET /api/admin/bookings/{id}/date-change/options`, `POST /api/admin/bookings/{id}/date-change`. Có
  trường hợp trong `AdminEndpointAuthorizationTests`, có nhãn audit ở frontend.

**File chính:**
- Backend: `Admin/Bookings/DateChangeRules.cs`, `DateChangeService.cs` (mới), `Bookings/BookingWriteSession.Changes.cs`
  (khóa lịch, chuyển đơn), `Configuration/BookingOptions.cs` (`DateChangeTiers`), `BookingEmail.cs`,
  `BookingEmailNotifier.cs`, `Admin/Audit/AuditEntry.cs`, `AdminEndpoints.cs`, `ServiceRegistration.cs`, migration
  `030_date_change.sql`.
- Frontend: `lib/admin/date-change.ts`, `hooks/useDateChange.ts`, `components/admin/DateChangePanel.tsx`,
  `AdminBookingPage.tsx`, `services/admin.ts`, `lib/admin/labels.ts`, `styles/admin-shell.css`.

**Lần làm tiếp, theo chỉ dẫn:**
1. Câu chèn check-in giả có thêm `checked_in_by` (tài khoản ADMIN của seed).
2. **Giữ assert phiên bản vé, tách thành 2 test:**
   - (a) đơn **đã có vé**: sau khi đổi ngày, `tour_tickets.version` tăng đúng 1; quét **QR cũ** ở lịch mới bị từ
     chối (409 "đã được cấp lại"); QR mới quét được. Lịch mới khởi hành ngày mai và ở trạng thái "Đảm bảo khởi
     hành", để check-in đang mở và QR cũ bị từ chối đúng vì phiên bản, không phải vì check-in chưa mở.
   - (b) đơn **chưa có vé**: đổi ngày thành công, không tạo vé, chỗ chuyển đúng.
   - Cả hai xanh ngay lần đầu; code đã tăng `version` đúng, không phải sửa code.
3. Teardown chắc hơn:
   - Mỗi đơn được dọn riêng; lỗi được gom lại và chỉ báo sau khi đã thử dọn hết.
   - Lịch tạm được ghi lại ngay khi tạo (chèn và đọc id trên cùng kết nối).
4. Sửa cảnh báo lint ở `labels.ts`.

**Kiểm tra không sót dữ liệu:**
- Ghi mốc `saihanh_public` trước khi chạy: id lớn nhất của lịch, đơn, vé, `booking_changes`, khoản hoàn; số check-in;
  tổng chỗ đã giữ.
- Sau khi chạy **toàn bộ** test DB, so lại: khớp đúng (883 / 161 / 1 / 0 / 27 / 0 / 75). Không còn nhật ký
  `booking.date_change` nào.

**Test thêm:**
- `DateChangeTests` (9): bậc phí, dưới 7 ngày, giá mới có giảm giá, lịch đắt hơn, số hoàn, em bé.
- `DateChangeDatabaseTests` (5):
  - đổi A→B đúng số chỗ; A→B và B→A song song không lệch chỗ;
  - đơn có vé: version +1 và QR cũ bị từ chối; đơn chưa có vé: không tạo vé;
  - lịch mới còn 1 chỗ, 2 đơn cùng đổi vào → đúng 1 thành công;
  - lịch đắt hơn, khách đã check-in, dưới 7 ngày → 409.
- Frontend `date-change` (khi nào hiện nút, khóa dưới 7 ngày, giải mã danh sách lịch).

**Kiểm tra tay:**
- Trang đơn admin của một đơn tour đã thanh toán, còn ≥ 7 ngày: "Đổi ngày" → danh sách lịch có lịch mờ kèm lý do
  → chọn lịch → đơn sang ngày mới.
- Trang đơn của khách có dòng "Đổi ngày khởi hành …"; trang vé có QR mới, QR in trước đó bị check-in từ chối.
- Đơn còn dưới 7 ngày: nút khóa, có giải thích.

## Việc chưa làm hoặc cần lưu ý

- **Chưa xem giao diện trên trình duyệt** (không tự mở Chrome). Các mục "kiểm tra tay" chưa ai làm.
- **Chưa thử VNPAY thật, không gửi email thật.**
- **6b không đổi `bookings.total`:** vẫn là số đã thu. Phần trả lại thể hiện ở khoản hoàn và "Lịch sử thay đổi".
  Báo cáo doanh thu thuần đã trừ hoàn tiền nên vẫn đúng.
- **Thứ tự khóa:** 6b khóa đơn trước rồi mới trả chỗ ở lịch (khác thứ tự lịch → đơn của 6c và hủy lịch). Có thể
  deadlock khi chạy đồng thời; đã bắt lỗi 1213 → 409 "vui lòng thử lại", giống hủy lịch.
