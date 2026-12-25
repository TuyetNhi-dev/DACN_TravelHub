# Báo cáo: sửa nghiệp vụ phân hệ quản trị, Đợt 1–5

Chạy 26/12/2026, không có người giám sát. Cả 5 đợt đều xong; Đợt 6 chỉ có kế hoạch
([plan-biz-6.md](plan-biz-6.md)). Chưa push, chưa tạo PR.

Mỗi đợt một nhánh, nhánh sau tách từ nhánh trước: `main` → `fix/biz-1-quick` → `fix/biz-2-sales-cutoff` →
`fix/biz-3-partner-orders` → `fix/biz-4-departure-changes` → `fix/biz-5-refunds`. Merge `fix/biz-5-refunds` là có đủ
5 đợt.

**Cách chạy test DB:** test DB (bật bằng `SAIHANH_DB_TESTS=1`) chạy trên **`saihanh_public`** (DB chỉ có dữ liệu demo),
bằng `Database__Name=saihanh_public`. Không chạy trên `saihanh_db`, vì DB đó có tài khoản người thật. Mọi email
trong test đi qua bộ gửi giả (`SilentEmailSender` hoặc bộ đếm trong test), không gửi email thật.

## Tổng hợp kết quả kiểm tra

Chạy ở cuối mỗi đợt: `dotnet test` (backend), `npm --prefix frontend test` (đã chạy `npm test` trong `frontend/`,
cùng lệnh) và `npm --prefix frontend run lint`.

| Đợt | Commit | `dotnet test` | Test DB (`saihanh_public`) | `npm test` | `lint` |
|---|---|---|---|---|---|
| 1 | `34896ac` | 977 qua, 12 bỏ qua | 2 lớp mới/sửa qua (thống kê, chặn trong SQL); chưa chạy toàn bộ | 364 qua | 0 lỗi, 0 cảnh báo |
| 2 | `59173b2` | 989 qua, 13 bỏ qua | 16/16 qua | 367 qua | 0 / 0 |
| 3 | `9b178d7` | 997 qua, 14 bỏ qua | 17/17 qua | 369 qua | 0 / 0 |
| 4 | `e748c6d` | 1004 qua, 15 bỏ qua | 18/18 qua | 370 qua | 0 / 0 |
| 5 | `fa7c5cc` | 1016 qua, 16 bỏ qua | 19/19 qua | 372 qua | 0 / 0 |

Số "bỏ qua" là các test DB khi không bật `SAIHANH_DB_TESTS`. Đợt nào cũng chạy thêm `npx tsc --noEmit`, không có
lỗi. Không chạy `npm run build`, vì không đổi cấu hình hay route.

Không đợt nào phải dừng. Có hai lần đỏ cần sửa, cả hai đều xanh ngay lần sửa đầu:
- **Đợt 2:** 3 test DB cũ đỏ. Hai test đặt chỗ vào lịch khởi hành trong 2 ngày tới, mà theo hạn chót mới thì lịch
  đó đã ngừng nhận khách: sửa test để mở bán lịch đó trong lúc chạy rồi trả lại. Một test ghi nhật ký bằng user id 1,
  id này mất sau khi chạy lại seed: đổi sang tài khoản ADMIN của seed.
- **Đợt 5:** test phân quyền báo route mới `…/refunds/{refundId}/retry` chưa có trường hợp kiểm: đã thêm.

## Migration và sao lưu

Mỗi migration đều sao lưu cả `saihanh_db` và `saihanh_public` ra `.local/` trước khi áp, rồi áp lên cả hai DB
(backend trên Mac demo cần cột mới). Không chạy `docker compose down -v`, không xóa dữ liệu thật.

| Migration | Nội dung | Sao lưu trước khi áp |
|---|---|---|
| 026 | `tour_departures.sales_close_days` (mặc định 2, CHECK 0–30) | `.local/saihanh_db_before_026_20261226-001846.sql`, `.local/saihanh_public_before_026_20261226-001846.sql` |
| 027 | `bookings.payment_due_at` + index | `.local/saihanh_db_before_027_20261226-003134.sql`, `.local/saihanh_public_before_027_20261226-003134.sql` |
| 028 | `refunds.created_by_user_id`, `resolved_by_user_id`, `resolved_at`, `policy_amount`, `retry_of_refund_id` (UNIQUE) + khóa ngoại | `.local/saihanh_db_before_028_20261226-004723.sql`, `.local/saihanh_public_before_028_20261226-004723.sql` |

Ghi thêm vào `saihanh_public` (không có migration), cũng sao lưu trước:
- Trước khi chạy test DB của Đợt 1: `.local/saihanh_public_before_biz1_20261226-000921.sql`.
- Trước khi chạy lại seed demo ở Đợt 4: `.local/saihanh_public_before_biz4_reseed_20261226-003955.sql`.

Seed demo đã chạy lại trên `saihanh_public` ở Đợt 2 và Đợt 4 để kiểm tra seed vẫn đúng. `saihanh_db` chỉ nhận
migration, không chạy seed và không chạy test.

---

## Đợt 1: sửa nhanh (`fix/biz-1-quick`, `34896ac`)

**Đã làm:**
1. **Điều kiện đơn tour** trong snapshot: "Chỗ được giữ trong N phút. Đơn được xác nhận ngay khi thanh toán thành
   công." N lấy theo `Booking:TourHoldMinutes`, không ghi cứng 10. Đơn cũ giữ nguyên snapshot.
2. **Nhãn trạng thái lịch:**
   - `guaranteed` = "Đảm bảo khởi hành": vẫn bán.
   - `closed` = "Chốt danh sách / Ngừng bán".
   - Đã đổi ở backend (`DepartureRules.StatusLabels`, file Excel danh sách đoàn có thêm dòng "Trạng thái lịch") và
     frontend (admin: nhãn, nút, khung "chưa đủ khách"; khách: nhãn trạng thái của đơn, dòng ghi chú ở trang tour).
   - Không có email nào ghi nhãn trạng thái lịch.
3. **Chuyển sang `guaranteed` khi số khách đã thanh toán (người lớn + trẻ em của đơn `confirmed`) chưa tới
   `min_guests`:** phải có lý do 5–500 ký tự; audit ghi "X/Y khách đã thanh toán". Không có lý do thì câu UPDATE
   đếm lại khách đã thanh toán (compare-and-set). Nút ghi "Đảm bảo khởi hành (X/Y khách đã thanh toán)" và hỏi lý
   do khi chưa đủ.
4. **Bán tiếp lịch `guaranteed`:** mọi truy vấn và kiểm tra bán (tìm tour, trang tour, đặt chỗ, giỏ hàng, gợi ý,
   trợ lý, đếm lịch ở admin, thống kê lịch ít khách) nhận `open` và `guaranteed`, qua `DepartureStatus.Sellable`.
   Có test quét toàn bộ mã nguồn backend để không còn `status = 'open'`.
5. **Khóa sửa lịch** `in_progress`, `completed`, `cancelled`: trả 409, và câu UPDATE kiểm lại trạng thái.
6. **Doanh thu Dashboard = doanh thu thuần**, công thức như trang Thống kê: Σ `payments.amount` (`status =
   'succeeded'`, `paid_at` trong kỳ) − Σ `refunds.amount` (`status = 'succeeded'`, `created_at` trong kỳ, chỉ
   khoản hoàn của thanh toán `succeeded`). Gán theo chi nhánh bán (`bookings.selling_branch_id`). Tiền hoàn cho
   thanh toán trễ/trùng (`refund_needed`) không bị trừ, vì chưa bao giờ là doanh thu.

**Thêm ngoài yêu cầu (để vòng đời lịch hợp lý):** cho chuyển `guaranteed` → `closed` và `closed` → `in_progress`.
Trước đây `guaranteed` chỉ sang được `in_progress`/`cancelled`, nên không chốt danh sách được.

**Test thêm:** `BookingSnapshotTests`, `DepartureSalesRulesTests` (nhãn, bán `guaranteed`, giỏ hàng, quét mã
nguồn, lý do khi chưa đủ khách, khóa sửa), `DepartureGuardDatabaseTests` (chặn trong SQL), thêm kiểm tra vào
`AdminStatsDatabaseTests` (Dashboard = thuần) và `ManifestExcelTests`. Frontend: `admin-departures`,
`departure-status`, `tour-display`.

**Kiểm tra tay trên giao diện:** admin `/admin/departures`:
- Nút "Đảm bảo khởi hành (X/Y …)" hiện đúng số; chưa đủ khách thì hỏi lý do.
- Nút "Chốt danh sách / Ngừng bán".
- Lịch đang đi hoặc đã xong không còn nút "Sửa".

Trang tour: lịch "Đảm bảo khởi hành" vẫn đặt được, hiện số chỗ. Dashboard: số doanh thu tháng này khớp với
"Doanh thu thuần" ở `/admin/thong-ke` cùng phạm vi.

**Lỗi mắc ở đợt này, sửa ở Đợt 2:** bộ giải mã dữ liệu admin bỏ qua `paidGuests`, nên nút luôn hiện 0 khách. Đã sửa
ở `59173b2`, kèm test. Nếu chỉ merge riêng Đợt 1 thì lỗi này còn.

## Đợt 2: hạn chót nhận khách (`fix/biz-2-sales-cutoff`, `59173b2`)

**Đã làm:**
- Migration 026 thêm `sales_close_days` (mặc định 2, cho phép 0–30). Form tạo, sửa và tạo hàng loạt có ô "Hạn chót
  nhận khách (ngày trước khởi hành)"; giá trị này có trong audit.
- Điều kiện bán: `departure_date − hôm nay > sales_close_days`.
  - Viết đúng một lần: `DepartureSales` (C#) và `DepartureSales.OnSaleSql`. Mọi truy vấn bán và câu UPDATE giữ chỗ
    dùng chung hằng này.
  - Có test quét mã nguồn để không ai viết lại điều kiện bằng tay.
- Trang tour (khung chọn ngày) ghi "Nhận khách đến hết ngày dd/MM/yyyy" (`lastBookingDate` = ngày đi −
  `sales_close_days` − 1).
- **Seed demo:** không cần đổi dữ liệu, vì các lịch còn bán trong kịch bản (giành chỗ cuối +10, lịch gần +12,
  Phú Quốc +30) đều xa hơn hạn chót. Đã thêm ghi chú và chạy lại seed để kiểm tra.

**Test biên:** đúng ngày đóng bán (không bán), trước 1 ngày (bán), sau 1 ngày (không bán); `sales_close_days = 0`
giữ quy tắc cũ; giá trị −1 và 31 bị từ chối. Test DB: câu UPDATE giữ chỗ từ chối đúng ngày đóng bán và nhận ngày
trước đó.

**Kiểm tra tay:**
- Tạo lịch với hạn chót 5 ngày, xem trang tour ghi đúng ngày cuối nhận khách.
- Lịch còn ≤ 2 ngày không còn trong danh sách "còn chỗ" và không đặt được.

## Đợt 3: đơn khách sạn / vé máy bay qua đối tác (`fix/biz-3-partner-orders`, `9b178d7`)

**Đã làm:**
1. **Hạn thanh toán:**
   - Nhân viên xác nhận đối tác → `payment_due_at` = lúc xác nhận + `Booking:PartnerPaymentHours` (mặc định 24
     giờ), ghi trong cùng transaction. Dùng cột riêng (migration 027) vì `hold_expires_at` đang là dấu hiệu "đơn
     giữ chỗ".
   - Tác vụ nền (chung với `TourHoldExpiryJob`) hủy đơn quá hạn đúng một lần: khóa dòng + compare-and-set, rồi
     gửi email báo hủy.
   - Thanh toán mô phỏng sau hạn: 409 `payment_overdue`, đơn bị hủy.
   - Tiền VNPAY tới sau khi đơn đã hủy: `refund_needed` như cũ (không đổi code).
2. **Email:** "Đối tác đã xác nhận đơn … – mời thanh toán trước HH:mm dd/MM/yyyy" khi xác nhận; "Đối tác từ chối
   đơn …" kèm lý do khi từ chối. Đơn giữ chỗ (tour, vé deal) bị từ chối thì nhận email báo hủy kèm lý do.
3. **Lý do:** hủy đơn chưa thanh toán và từ chối đơn phải nhập lý do 5–500 ký tự (`{ reason }`). Lý do ghi vào
   tóm tắt audit và gửi trong email.

**Thay đổi hợp đồng API:** `POST /api/admin/bookings/{id}/cancel` và `/reject` **bắt buộc** body `{ reason }`.
Frontend admin đã sửa theo; client khác gọi không có body sẽ nhận 400.

**Test thêm:** `PartnerOrderTests` (hạn mặc định, có thể thanh toán trước hạn, lý do, nội dung hai email) và
`PartnerOrderDatabaseTests`: xác nhận đặt hạn ~24 giờ; quá hạn thì hai lượt quét chạy song song chỉ hủy một lần;
thanh toán sau đó bị 409. Frontend: `partner-orders`.

**Kiểm tra tay:**
- Admin xác nhận một đơn khách sạn: trang đơn của khách hiện "Đối tác đã xác nhận. Vui lòng thanh toán trước …".
- Bấm "Đối tác từ chối" / "Hủy đơn" thì hỏi lý do.
- Nếu có SMTP thật: xem 2 email mới.

## Đợt 4: thay đổi lịch khởi hành (`fix/biz-4-departure-changes`, `e748c6d`)

**Đã làm:**
1. **Đổi (hoặc xóa) điểm hay giờ tập trung:**
   - Sau khi lưu, mỗi đơn `confirmed` nhận một email "Thay đổi điểm/giờ tập trung". Email gửi ngoài transaction;
     gửi lỗi chỉ ghi log, không làm hỏng việc sửa.
   - Form sửa lịch cảnh báo "Sẽ gửi thông báo cho N khách đã thanh toán", với N = số đơn đã thanh toán; mỗi đơn
     một email, đơn đặt hộ gửi thêm cho người liên hệ.
2. **Check-in chỉ mở với lịch `guaranteed`, `closed`, `in_progress`.** Lịch `open` báo "Lịch chưa "Đảm bảo khởi
   hành" hoặc "Chốt danh sách": chưa mở check-in". Câu SQL khóa hành khách kiểm lại trạng thái lịch.
3. **Seed demo:** lịch check-in (ngày mai) và lịch nhắc khởi hành (+2) là lịch [DEMO], được chuyển sang
   `closed`. Như vậy bước check-in trong kịch bản demo vẫn chạy, và đúng thực tế vì hai lịch này đã qua hạn chót
   nhận khách. Seed dừng với thông báo nếu lịch check-in không phải lịch [DEMO].

**Test thêm:** `MeetingChangeTests` (khi nào tính là đổi, nội dung email), `MeetingChangeDatabaseTests` (mỗi đơn
đã thanh toán nhận đúng 1 email; lưu lại cùng điểm thì không gửi), `TicketCheckInTests` (trạng thái được
check-in). Frontend: cảnh báo trong `admin-departures`.

**Kiểm tra tay:**
- Sửa điểm tập trung một lịch có khách đã thanh toán: xem cảnh báo, lưu, xem log (hoặc hộp thư nếu có SMTP).
- Màn check-in của lịch `open` hiện thông báo chưa mở; lịch "Chốt danh sách" check-in được.
- Chạy lại kịch bản demo bước check-in sau khi reset seed trên DB demo chính.

## Đợt 5: hoàn tiền (`fix/biz-5-refunds`, `fa7c5cc`)

**Đã làm:**
1. **"Tạo lại khoản hoàn"** (quản lý chi nhánh, ADMIN) cho khoản `failed`:
   - Tạo khoản `pending` mới cùng số tiền, `retry_of_refund_id` trỏ về khoản cũ, có audit.
   - Mỗi khoản thất bại chỉ tạo lại một lần (UNIQUE; lần thứ hai trả 409).
   - Tổng tiền hoàn (chờ + đã hoàn) của một thanh toán không vượt số đã thu: kiểm trong transaction, có khóa dòng
     `payments`; vượt thì 409.
2. **Tách người duyệt:**
   - Khoản hoàn cao hơn bảng phí (`amount > policy_amount`), hoặc nhân viên tự chọn số tiền khi không có bảng phí
     (khách sạn, vé), thì người đánh dấu "đã hoàn" phải khác người tạo (403 kèm lý do). Câu UPDATE kiểm lại.
   - Khoản đúng bảng phí giữ như cũ.
   - Mỗi khoản hoàn mới ghi người tạo (khách tự hủy / hệ thống = không có) và `policy_amount`: hủy theo bảng phí =
     số theo bảng; công ty hủy lịch = 100%; thanh toán trễ = toàn bộ.
3. **Hàng đợi hoàn tiền và trang đơn** hiện người tạo, người xử lý, "Tạo lại từ khoản #…", "Đã tạo lại thành khoản
   #…", và ghi chú cần người thứ hai. Trang đơn có nút "Tạo lại khoản hoàn".

**Test thêm:** `RefundControlTests` (khi nào cần người thứ hai, chặn người tạo, giới hạn theo số đã thu) và
`RefundControlDatabaseTests`:
- Hủy đơn đã thanh toán bằng VNPAY, hoàn 100% (cao hơn bảng phí).
- Người tạo đánh dấu đã hoàn: 403.
- Người khác đánh dấu thất bại → tạo lại có liên kết → tạo lại lần hai: 409.
- Vượt số đã thu: 409.

Thêm trường hợp phân quyền cho route mới. Frontend: `admin-refunds`.

**Kiểm tra tay:**
- Hủy hộ một đơn đã thanh toán (VNPAY) với số hoàn cao hơn bảng phí: đăng nhập tài khoản đã tạo thì không đánh
  dấu "Đã hoàn" được (thấy lỗi); tài khoản khác thì được.
- Đánh dấu "Hoàn thất bại" rồi bấm "Tạo lại khoản hoàn".
- Xem `/admin/refunds` hiện người tạo/xử lý.

---

## Việc chưa làm hoặc cần lưu ý

- **Khoản hoàn của thanh toán mô phỏng vẫn tự "đã hoàn" ngay khi tạo,** như trước. Quy tắc người thứ hai chỉ áp
  cho khoản `pending` (VNPAY/SePay), vì khoản mô phỏng không có bước "đánh dấu đã hoàn". Muốn áp cả cho mô phỏng
  thì phải đổi luồng (để `pending`): cần quyết định.
- **Khoản hoàn cũ** (trước migration 028) có cột mới để trống, nên coi như do hệ thống tạo và không cần người thứ
  hai.
- **Chưa xem giao diện trên trình duyệt** (theo yêu cầu không tự mở Chrome). Các mục "kiểm tra tay" ở trên chưa ai
  làm.
- **Chưa chạy luồng VNPAY thật**, không gửi email thật.
- **Khách không thấy nhãn riêng cho lịch `closed`** (nhãn khách chỉ có "Đảm bảo khởi hành", "Đang diễn ra", "Chuyến
  đi đã hoàn tất"). Chủ ý như vậy, vì `closed` không có nghĩa là chắc chắn đi.
- **API hủy/từ chối giờ bắt buộc lý do;** cần báo nhóm nếu có công cụ nào khác gọi API này.
- **Phải áp migration 026–028 trên mọi DB chạy code mới.** Trên máy này đã áp cho `saihanh_db` và `saihanh_public`.
  `init-public-db.sh` và `database/local/init-db.sh` tự chạy đủ khi tạo DB mới.
- **Đợt 6** chỉ có kế hoạch; cần chốt trước khi code: cách thu thêm khi đổi sang lịch đắt hơn, phí đổi ngày, và
  khách có tự làm trên web hay không.
