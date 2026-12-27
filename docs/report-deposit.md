# Báo cáo: Đặt cọc 50% cho tour (27/12/2026)

Làm trên nhánh `dev`, các commit nhỏ theo từng phần, **chưa push**. Không mở Chrome. Test DB chỉ chạy trên
`saihanh_public`.

## 1. Kết quả Bước 0

- `git fetch --all --prune`, `git checkout dev`, `git pull --ff-only`: đã cập nhật; working tree sạch.
- `git branch -a`: `dev`, `main`, `remotes/origin/dev`, `remotes/origin/main` (và `origin/HEAD → origin/main`).
  Trên remote **không còn nhánh nào ngoài `main` và `dev`**.
- `git tag -l "archive/*"`: không có tag nào.
- Đã đọc trước: `CancellationPolicy`, `BookingOptions` (bảng phí), `PaidCancellationService`, hủy bớt khách (6b), đổi
  ngày (6c), luồng VNPAY, job hết hạn (đơn đối tác của Đợt 3), hoàn tiền hai người duyệt, `TourTerms`, `AdminStats`.
- Sao lưu trước migration: `.local/backup-saihanh_public-before-032-202612270816.sql`.

## 2. Danh sách commit

| Commit | Nội dung |
|---|---|
| `af49e71` | Migration 032 cho đặt cọc và phần còn lại |
| `e3cf513` | Quy tắc đặt cọc và công thức chung (thuần, có test) |
| `ad5884f` | Đặt cọc, trả phần còn lại bằng giao dịch VNPAY mới, tự hủy khi quá hạn, nhắc một lần, chặn vé và check-in khi còn nợ |
| `17109cd` | Phía nhân viên: hủy bớt khách, đổi ngày, hủy đơn đã trả với đơn cọc; lọc theo hạn trả; "Còn phải thu"; dữ liệu cho trợ lý AI |
| `6efa84d` | Giao diện: chọn hình thức thanh toán, trả phần còn lại, cột và bộ lọc admin, lịch sử thanh toán, điều khoản |
| (commit báo cáo này) | Tài liệu: API, cấu hình, ROADMAP, báo cáo |

## 3. Số test trước / sau

| Bộ | Trước | Sau |
|---|---|---|
| Backend `dotnet test` | 1191 đạt, 31 bỏ qua | **1219 đạt**, 37 bỏ qua, 0 trượt |
| Test DB `SAIHANH_DB_TESTS=1 Database__Name=saihanh_public` | 1220 đạt, 2 bỏ qua | **1254 đạt**, 2 bỏ qua, 0 trượt; dữ liệu trước/sau khớp |
| Frontend `npm test` | 394 | **401** đạt |
| Eval AI offline (provider giả) | 44/44 | **44/44** |
| `npm run lint` / `npx tsc --noEmit` / `npm run build` | sạch | sạch / không lỗi / đạt |

Test cũ về hủy đơn, hủy bớt khách và đổi ngày vẫn xanh. **Không giá trị kỳ vọng nào bị sửa.** Có 3 file test
frontend (`partial-cancel`, `partner-orders`, `tour-program`) phải thêm module mới `deposit-decode` vào danh sách module
dựng cho `services/bookings.ts`; đây là phần dựng môi trường test, không đụng giá trị kỳ vọng. File tri thức của trợ lý
Hành được sinh lại (`npm run export:assistant-knowledge`) vì chính sách hủy đổi chữ.

## 4. Bảng 5 ví dụ tour 10.000.000 đ (bậc phí mặc định), kết quả test thật

| Trường hợp | Đã trả | Phí | Hoàn | Test |
|---|---|---|---|---|
| Trả hết, hủy trước 20 ngày | 10tr | 1tr | 9tr | `The_fee_is_on_the_tour_value…(10000000, 20, 1000000, 9000000)` ✅ |
| Cọc, hủy trước 20 ngày | 5tr | 1tr | 4tr | `…(5000000, 20, 1000000, 4000000)` ✅ |
| Cọc, hủy trước 10 ngày | 5tr | 3tr | 2tr | `…(5000000, 10, 3000000, 2000000)` ✅ |
| Trả hết, hủy trước 5 ngày | 10tr | 5tr | 5tr | `…(10000000, 5, 5000000, 5000000)` ✅ |
| Cọc, quá hạn, tự hủy | 5tr | 5tr | 0 | `A_deposit_left_unpaid_past_the_due_day_is_cancelled_with_nothing_back` ✅ |

Ở ca tự hủy, job chạy từ 00:00 ngày khởi hành − 6, tức còn 6 ngày. Mốc này rơi vào bậc phí ≥ 4 ngày (50%) như ở mốc 7
ngày.

Các test khác theo yêu cầu, đều xanh:

| Yêu cầu | Test |
|---|---|
| Còn 14 ngày: không có lựa chọn cọc, API từ chối | `A_deposit_needs_15_days…` (thuần); `A_deposit_is_refused_under_15_days` (DB, trả 400 `paymentPlan`) |
| Ngày giá ưu đãi không cho cọc | `A_deposit_needs_15_days…(30, nonRefundable: true)` |
| IPN trả phần còn lại gọi 2 lần chỉ ghi 1 lần; số tiền lệch bị từ chối | `A_deposit_confirms_the_order_and_the_balance_paid_by_vnpay_is_recorded_once` (DB); `The_balance_callback_is_checked…` (thuần) |
| Email nhắc chỉ gửi một lần | `The_balance_reminder_is_sent_once` (DB) |
| Đơn còn nợ không check-in được | `A_deposit_order_still_owing_cannot_be_checked_in` (DB, trả 409) |
| Hủy bớt khách với đơn đã cọc tính đúng công thức | `Removing_a_traveller_from_a_deposit_order_follows_the_formula` (thuần và DB) |
| Quá hạn: tự hủy theo chính sách, trả chỗ, hoàn theo công thức, audit hệ thống, email | `An_overdue_deposit_order_is_cancelled_under_the_policy_and_gives_its_seats_back` (DB) |
| Đơn trả hết không đổi kết quả | `Paid_in_full_quotes_are_unchanged_by_the_new_formula`, `A_paid_in_full_date_change_never_asks_for_more` |

## 5. Các quyết định

**Bạn đã chọn (hỏi trước khi làm):**
- **Đổi ngày đơn đã trả hết:** giữ như cũ, không bao giờ đòi thêm tiền. Đơn cọc theo công thức mới.
- **Cổng trả cọc và phần còn lại:** VNPAY và thanh toán mô phỏng. SePay chỉ dùng cho trả hết.
- **Mốc quá hạn:** trả được đến hết ngày khởi hành − 7; từ 00:00 ngày khởi hành − 6 (giờ Việt Nam) thì quá hạn.
- **Email nhắc:** cờ riêng `Booking:Deposit:ReminderEnabled`, bật mặc định, chạy cùng job quét giữ chỗ.

**Tôi tự chọn (quyết định nhỏ), kèm lý do:**
1. **Số còn nợ lưu ở cột `bookings.balance_due`**, không suy ra từ phí. Lý do: ca "đổi ngày không đòi thêm" ở trên làm
   tổng phí ghi lại lớn hơn số thật sự giữ lại. "Đã trả" vẫn tính từ bảng `payments` trừ các khoản hoàn.
2. **Thêm cột `bookings.order_value`** (giá trị đơn sau thay đổi). Lý do: `bookings.total` không đổi sau hủy bớt khách
   (6b) hay đổi ngày (6c). Chỉ đơn cọc tính theo cột này; đơn trả hết vẫn tính theo `total` để kết quả giữ nguyên.
3. **`audit_logs.actor_user_id` cho phép NULL** với thao tác của hệ thống (tự hủy). Trang nhật ký hiện "Hệ thống".
   Lý do: đề bài yêu cầu ghi audit, mà job không có người thao tác.
4. **Khoản hoàn chia qua các lần thanh toán, mới nhất trước.** Lý do: đơn cọc trả hai lần có thể cần hoàn nhiều hơn
   một lần thanh toán. Đơn trả một lần vẫn ra một dòng hoàn như cũ.
5. **Đơn còn nợ: khi hủy bớt khách hay đổi ngày, nhân viên không chỉnh tay số hoàn.** Số hoàn đi theo công thức. Lý do:
   miễn phí cho đơn còn nợ phải là giảm nợ, không phải hoàn tiền. Đơn đã trả hết vẫn được miễn phí như trước.
6. **Đơn còn nợ không đổi được sang lịch giá ưu đãi**, vì lịch ưu đãi bắt buộc trả hết. Cũng không đổi được sang lịch
   còn dưới 15 ngày (đúng đề bài). Khi đổi ngày, hạn trả tính lại theo ngày mới và email nhắc được gửi lại một lần.
7. **Trang VNPAY trả phần còn lại mở 15 phút**, nhưng không quá hạn trả.
8. **IPN trả phần còn lại về sau hạn mà job chưa kịp hủy** (đơn vẫn đang khóa ở trạng thái đã xác nhận): vẫn ghi nhận,
   giống luật E1 của giữ chỗ.
9. **Check-in đơn còn nợ trả 409 "còn nợ phần còn lại"** thay vì 404 "không tìm thấy hành khách", để HDV biết lý do.
10. **"Còn phải thu"** tính tới hiện tại, không theo kỳ đang chọn, không cộng vào doanh thu. Doanh thu vẫn là tiền thực
    thu trừ tiền đã hoàn, nên tiền cọc vào doanh thu lúc thu và phần còn lại vào lúc trả. Dashboard và Thống kê dùng
    chung công thức đó, ra cùng một con số.
11. **Phí ghi vào `booking_changes`** của đơn cọc là phí theo bảng.

**Phát hiện, chưa sửa:** do `bookings.total` không đổi sau 6b/6c, một đơn **đã trả hết** bị hủy bớt khách rồi sau đó
hủy cả đơn vẫn được báo giá trên tổng ban đầu, nên có thể hoàn quá số đã thu. Tôi giữ nguyên vì yêu cầu "đơn trả hết
giống hệt trước". Nên sửa riêng, ví dụ dùng `order_value` cho mọi đơn, nếu bạn đồng ý.

## 6. Lệnh chạy migration cho `saihanh_db` (bạn tự chạy)

```bash
cd /Users/tuyetnhi/DACN_TravelHub
docker exec saihanh-mysql sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysqldump -uroot --single-transaction --routines --triggers saihanh_db' \
  > .local/backup-saihanh_db-before-032-$(date +%Y%m%d%H%M).sql
docker exec -i saihanh-mysql sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot saihanh_db' \
  < database/migrations/032_tour_deposit.sql
```

Kiểm tra: `SHOW COLUMNS FROM bookings LIKE 'balance%';` có `balance_due`, `balance_due_at`,
`balance_reminder_sent_at`; `SHOW COLUMNS FROM audit_logs LIKE 'actor_user_id';` cho phép NULL. Trên `saihanh_public`,
file 032 được áp làm 3 lần trong lúc làm (bản đầu, rồi thêm `audit_logs`, rồi thêm `order_value`); cấu trúc cuối cùng
đúng bằng file hiện tại.

## 7. Cách bấm thử trên giao diện

Chạy API ở Development (thanh toán mô phỏng bật sẵn) và web, dùng DB `saihanh_public`. Đăng nhập `demo01@` (khách) và
`quantri@` (admin).

1. **Tạo đơn cọc.**
   - Chọn tour có lịch còn từ 15 ngày trở lên và không ghi "Giá ưu đãi", bấm Đặt tour, rồi Điền thông tin.
   - Ở bước **Xác nhận**, chọn **"Đặt cọc 50%"**. Màn hình hiện tiền cọc, phần còn lại, hạn trả và câu "quá hạn chưa
     thanh toán, đơn sẽ tự hủy theo chính sách hủy". Với lịch dưới 15 ngày chỉ có "Trả hết", kèm lý do.
   - Bấm **Xác nhận & thanh toán**. Khung Thanh toán ghi "Tiền cọc".
   - Bấm "Thanh toán (mô phỏng)" hoặc VNPAY sandbox. Đơn chuyển "Đã xác nhận"; trang đơn hiện Đã trả / Còn lại /
     Hạn trả; chưa có nút "Xem vé điện tử".
2. **Trả phần còn lại.**
   - Trên trang đơn, khung **"Thanh toán phần còn lại"** có VNPAY và mô phỏng (không có SePay). Trả xong thì hết nợ và
     nút vé điện tử hiện ra.
   - Admin `/admin/bookings`: cột "Đã thu / Còn nợ", bộ lọc "Hạn trả (đặt cọc)". Trang đơn có "Lịch sử thanh toán".
   - `/admin/thong-ke`: "Còn phải thu (đặt cọc)".
3. **Ép quá hạn để xem tự hủy.**
   - Tạo đơn cọc mới, chỉ trả cọc.
   - Sao lưu `saihanh_public` rồi chạy (thay mã đơn):
     ```sql
     UPDATE bookings SET balance_due_at = UTC_TIMESTAMP(6) - INTERVAL 1 MINUTE WHERE booking_code = 'SH…';
     ```
   - Trong vòng khoảng 30 giây (`Booking:HoldSweepSeconds`), tác vụ nền hủy đơn: chỗ được trả lại lịch, hoàn theo công
     thức (với bậc phí mặc định thường là 0 khi còn ít ngày), `/admin/audit-logs` có dòng "Hệ thống tự hủy…", khách
     nhận email báo hủy (cần cấu hình Email).
   - Xem email nhắc: đặt `balance_due_at = UTC_TIMESTAMP(6) + INTERVAL 1 DAY, balance_reminder_sent_at = NULL` cho một
     đơn cọc còn nợ. Lần quét kế tiếp gửi đúng một email "Nhắc thanh toán phần còn lại".

Chưa xem giao diện trên trình duyệt (theo quy tắc không tự mở Chrome). Mới có test, lint, kiểu và build; các bước trên
cần bấm tay.
