# Lộ trình phát triển SàiHành (TravelHub)

> Ưu tiên số 1: phân hệ **TOUR** (mô hình Saigontourist) phải chạy hoàn chỉnh trước khi mở rộng sang khách sạn và chuyến bay.
> Phần **vé deal** (commit c84bb70 wip) tạm dừng cho đến Tuần 9.

---

## Trạng thái hiện tại

Cập nhật 29/12/2026. Chi tiết từng việc ở bảng "Việc còn lại" bên dưới. Từ 26/12 làm trên nhánh `dev`, kiểm tra xong mới merge vào `main` ([branching.md](branching.md)); `main` đã merge `dev` qua PR #25 (27/12). Trên `dev`, chưa merge `main`: bốn lỗi từ đợt thử bản demo công khai (28/12), quản trị doanh thu theo hạng giá (28/12), trả lời khách trong Yêu cầu dịch vụ (29/12).

| Phần | Trạng thái |
|---|---|
| Tour: tìm, lọc, sắp xếp ở server; lịch âm và ngày lễ; thời tiết; bản đồ lộ trình; gợi ý tour (9.3, theo ngân sách) | ✅ Xong |
| Đặt tour `/dat-tour`: giữ chỗ 10 phút bằng UPDATE có điều kiện, tác vụ nền trả chỗ đúng 1 lần, giá do server tính, gợi ý lịch gần khi hết chỗ | ✅ Xong |
| Khách sạn, vé máy bay: báo giá của đối tác, chờ nhân viên xác nhận; vé deal có quỹ ghế, giữ ghế như tour | ✅ Xong |
| Thanh toán: mô phỏng (mặc định), VNPAY sandbox (đã chạy thử), SePay (code xong, chưa chạy sandbox thật; nút tự ẩn khi server chưa cấu hình SePay) | ✅ / 🟡 SePay |
| Tài khoản: đăng ký bằng mã email, đăng nhập Google; 5 tác nhân (Vãng lai, CUSTOMER, STAFF, BRANCH_MANAGER, ADMIN) theo phạm vi chi nhánh, xem [role-matrix.md](architecture/role-matrix.md) | ✅ Xong |
| Admin: tour, lịch khởi hành, đơn, hoàn tiền, khách hàng, nhân viên, nhật ký thao tác, mã giảm giá, hóa đơn VAT, check-in QR, danh sách đoàn + Excel, thống kê kinh doanh | ✅ Xong |
| Trợ lý Hành (Gemini, tool calling, chống prompt injection) | ✅ Xong |
| Trợ lý vận hành theo vai trò trong `/admin` (chỉ đọc, soạn nháp, bản tin, rà soát nhật ký); eval Gemini thật lần 2: 39/40 | ✅ Xong 26/12/2026; sửa lỗi sập trang 28/12 (đã chạy lại trên Chrome) |
| Dự báo số khách từng lịch (pickup, SSA mùa vụ, backtest), cột dự báo, biểu đồ, thẻ Dashboard, tool AI | ✅ Xong 26/12/2026 (chưa xem trên trình duyệt) |
| Đặt cọc 50% cho tour: trả phần còn lại qua VNPAY/mô phỏng, nhắc, tự hủy quá hạn; công thức chung cho hủy, hủy bớt khách, đổi ngày | ✅ Xong 27/12/2026 (chưa xem trên trình duyệt) |
| Quản trị doanh thu: hạng giá theo lịch (Littlewood / EMSR-b trên nhu cầu chưa kẹp), hạn mua, giới hạn bán; bật bằng `RevenueManagement:FareClassesEnabled` | ✅ Xong 28/12/2026 (chưa xem trên trình duyệt) |
| Trả lời khách trong Yêu cầu dịch vụ: email kèm lịch sử tin nhắn, trang "Yêu cầu của tôi", chấm đỏ tin mới | ✅ Xong 29/12/2026 (chưa xem trên trình duyệt) |
| Điều hành tour (việc 13–16): ghi chú từng khách, lịch chưa đủ khách, email nhắc trước khởi hành, khách thấy trạng thái lịch | ✅ Xong 13/12/2026 (chưa xem trên trình duyệt) |
| DB: MySQL Docker local, migration 001–034 (đã áp cả `saihanh_db` và `saihanh_public`), 035 mới áp `saihanh_public`, seed 001–016, seed demo 000 → 001 → 002; lịch sử dự báo mô phỏng chỉ ở `saihanh_public` | ✅ Xong (Aiven hết hạn 21/12) |
| Chạy trọn kịch bản demo trên trình duyệt, chụp ảnh báo cáo | 🟡 Chạy 14/12/2026: bước 1–15 đúng (bước 15 chỉ thử `demo01@`); sửa trang Thống kê vỡ bố cục (`fix/admin-stats-layout`); còn danh sách lỗi nhỏ (nút "Đặt tour" có thể bị che, kịch bản bước 7 cũ, câu "Điều kiện" của đơn tour, hai cách đếm trên Dashboard, tên file Excel lặp "SH-"). Ảnh trong `.local/demo-screens/` (không commit) |

---|---|
| Schema nền + seed tour (20 tour seasonal) | ✅ Xong |
| Giữ chỗ tour 10 phút — atomic UPDATE chống oversell | ✅ Xong |
| TourHoldExpiryJob — trả ghế đúng 1 lần có FOR UPDATE | ✅ Xong |
| Thanh toán mô phỏng — idempotency key, 409 hold_expired | ✅ Xong |
| Countdown frontend, trang chi tiết đơn, hủy đơn | ✅ Xong |
| Auth OTP email, phân quyền 3 vai trò | ✅ Xong |
| VNPAY Part A — VnPayPaymentGateway, chữ ký HMAC-SHA512, 17 tests | ✅ Xong |
| VNPAY Part B — InitiateVnPayAsync, ConfirmVnPayAsync, VnPayConfirmDecision, 10 tests | ✅ Xong |
| Migration 011 — gateway_meta, refund_needed | ✅ Đã chạy trên DB local (kiểm bằng `database/checks/migration_status.sql`) |
| Phân trang tour phía backend (offset `page`/`pageSize`) | ✅ Xong |
| Lọc tour phía backend (8.1): API và trang `/tours` (kể cả vùng khởi hành) | ✅ Xong |
| Lịch lọc ngày trên `/tours` (mỗi ngày ghi số tour, theo các bộ lọc khác) | ✅ Xong 24/11/2026 |
| Dọn validateStay | ✅ Xong |

---

## Lộ trình tới khi chốt tính năng (hạn chót 18/12)

Cập nhật 15/12/2026. Làm theo thứ tự: xong việc trước mới làm việc sau; xong sớm thì làm tiếp việc kế, không chờ ngày.

**Mốc cố định**

| Ngày | Mốc |
|---|---|
| 18/12/2026 | **CHỐT TÍNH NĂNG.** Sau ngày này không thêm tính năng, chỉ sửa lỗi và viết tài liệu |
| 21/12/2026 | **Aiven hết hạn.** Cả nhóm phải chạy DB bằng Docker (10.3) trước ngày này |
| 21–27/12/2026 | Nộp báo cáo |
| Từ 28/12/2026 | Bảo vệ trước hội đồng |

**Đã xong**

| Việc | Ghi chú |
|---|---|
| Admin 5 phần | Xem [admin-spec.md](architecture/admin-spec.md) |
| Mã giảm giá | PR #6 `feat/promotions` |
| Hóa đơn VAT | PR #7 `feat/vat-invoice` |
| SePay | Code xong 09/12/2026: form thanh toán, IPN, và xác nhận khi khách quay về qua API tra đơn của SePay (`POST /api/bookings/{id}/pay/sepay/verify`, chạy được trên localhost không cần IPN); chống ghi trùng theo `sepay-{mã đơn}`. **Chưa chạy sandbox thật** (chưa có khóa); thanh toán lại SePay cho cùng mã đơn có thể bị từ chối. Demo dùng VNPAY. Xem [sepay.md](setup/sepay.md) |
| Trợ lý Hành | Gemini + tool calling, bộ 46 câu đánh giá ([ai-assistant.md](setup/ai-assistant.md)) |
| Gợi ý tour 9.3 | PR #8 `feat/tour-suggestions` |
| Gợi ý tour theo ngân sách | Tab "Theo ngân sách" trong ô tìm kiếm trang chủ → trang `/tour/ngan-sach`; `GET /api/tours/budget`, tool `budget_tours` |
| Seed demo | `database/seeds/demo/`: 000 reset, 001 dữ liệu demo, 002 đơn cho trang Thống kê (28 đơn DEMO-S… trong 58 ngày, 4 chi nhánh). Thứ tự: 000 → 001 → 002 → đặt mật khẩu demo ([BAN-GIAO.md](BAN-GIAO.md) mục 3) |

**Việc còn lại, theo thứ tự**

| # | Việc | Ghi chú | Trạng thái |
|---|---|---|---|
| 1 | Merge các nhánh đang treo: `chore/demo-seed` → nhánh sửa giao diện admin → `feat/assistant-hanh` → `feat/budget-tours` | Đã vào `main` 06/12/2026, kèm `fix/ui-responsive-audit` và `fix/search-ignore-spaces` | ✅ Xong 06/12/2026 |
| 2 | Phân vai trò: ma trận quyền chức năng × 5 tác nhân (Khách vãng lai, CUSTOMER, STAFF, BRANCH_MANAGER, ADMIN) lấy từ code thật; tạo 2 tài khoản nhân viên demo (STAFF, BRANCH_MANAGER); kiểm tra từng vai trò | Khách vãng lai là người chưa đăng nhập, không phải vai trò trong DB. Đối chiếu với mục 3 của [admin-spec.md](architecture/admin-spec.md) và [ADR 003](architecture/decisions/003-branch-scopes.md); ghi chỗ nào code khác tài liệu | ✅ Xong 06/12/2026: [role-matrix.md](architecture/role-matrix.md); tài khoản `nhanvien.hn@`, `quanly.hn@saihanh.example` (chi nhánh HN) trong seed demo; cột ADMIN: có tài khoản demo `quantri@saihanh.example` từ 11/12/2026, chưa thử lại từng chức năng |
| 3 | Nút liên hệ nổi: Trợ lý Hành, Zalo, Messenger, hotline | Link demo đặt trong `site-contact.ts`; không dùng tài khoản cá nhân thật | ✅ Xong 07/12/2026: Zalo đọc `NEXT_PUBLIC_ZALO_URL` (popover QR trên màn ≥768px); Messenger tạm dẫn về trang trợ giúp `/tro-giup#lien-he` |
| 4 | Dự báo thời tiết trên trang tour + tool cho trợ lý | Open-Meteo; đọc điều khoản sử dụng trước khi code | ✅ Xong 07/12/2026: `GET /api/tours/{id}/weather` (≤16 ngày dự báo từng ngày, xa hơn trung bình tháng 3 năm, cache 3 giờ/24 giờ, lỗi thì ẩn khung), tool `weather_forecast`; tọa độ 38 điểm từ OpenStreetMap (migration 023, seed 011, đã chạy DB local); chưa xem giao diện trên trình duyệt, chưa thử tool với Gemini thật |
| 5 | Sửa gửi email SMTP | Kẹt quá nửa ngày thì bỏ qua, ghi lý do vào đây | ✅ Xong 07/12/2026: lỗi do `Email:Password` không phải Mật khẩu ứng dụng (Gmail trả 535); đặt Mật khẩu ứng dụng mới, OTP đặt lại mật khẩu đã tới hộp thư; code không đổi, cách kiểm tra ghi trong [email.md](setup/email.md) |
| 6 | Chạy thử 1 cổng thanh toán sandbox (VNPAY hoặc SePay) | Kẹt quá nửa ngày thì bỏ qua, ghi lý do vào đây | ✅ Xong 07/12/2026: VNPAY sandbox (`sandbox.vnpaytest.vn`) thẻ NCB, 2 đơn tour `confirmed` qua trang return, 1 lần khách hủy ghi `failed` (mã 24); IPN chưa chạy thật (cần URL public); kết quả trong [vnpay.md](setup/vnpay.md) |
| 7 | Rà bảo mật (`/agent-skills:security-and-hardening`), sửa lỗi nặng | | ✅ Xong 08/12/2026: không có lỗi nặng; sửa thanh toán trùng, security header, ẩn tên DB, `npm audit fix`; đăng nhập chưa khóa theo tài khoản ghi là hạn chế đã biết. Xem [security-review.md](architecture/security-review.md) |
| 8 | Ảnh cho tour còn thiếu; sửa lỗi từ đợt kiểm thử | | 🟡 Ảnh xong 08/12/2026 (seed 012, còn 15 tour dùng ảnh minh họa). 11/12/2026: 8b trợ lý Hành chống prompt injection (scope-05; 5 câu tấn công mới, đánh giá 42/45 → 43/45, xem [assistant-eval-report.md](testing/assistant-eval-report.md)); lịch trình ngày cuối của TOUR001–050 đưa khách về nơi khởi hành (seed 013). Còn lại: các lỗi khác trong danh sách của Hải |
| 9 | Dự phòng: chỉ sửa lỗi, cập nhật tài liệu, chụp ảnh cho báo cáo | | 🟡 09/12/2026: sửa câu chữ giữ chỗ, VNPAY trả 409 cho đơn không giữ chỗ. 11/12/2026: trang đặt tour riêng `/dat-tour` (Điền thông tin → Xác nhận, giá từ `POST /api/bookings/tours/quote`); tài khoản demo ADMIN `quantri@saihanh.example`; kịch bản demo bước 4–9 chạy thử qua API đều đúng; [BAN-GIAO.md](BAN-GIAO.md) cho người tiếp quản (kèm lưu ý ngày demo); nút "In phiếu xác nhận" trên trang đơn (`window.print`); trợ lý truyền khoảng ngày khi khách nêu tháng (search-03); ô tìm kiếm chỉ hiện viền focus khi dùng bàn phím (Tab), không hiện khi click; nút "Lên đầu trang" trong cột nút nổi. Chưa: chạy trọn kịch bản trên trình duyệt, chụp ảnh báo cáo |
| 10 | Gợi ý lịch gần nhất khi lịch đã chọn hết chỗ hoặc không đủ chỗ (`feat/nearby-departures`) | Không thêm endpoint: lấy từ lịch trong `GET /api/tours/{id}`; không có lịch gần thì dùng gợi ý 9.3 | ✅ Xong, đã merge 13/12/2026: trang tour và `/dat-tour` hiện lý do và tối đa 3 lịch cùng tour (±30 ngày, gần ngày nhất trước) còn đủ chỗ, bấm để chọn, giữ số khách; 409 khi bấm "Xác nhận & thanh toán" thì tải lại số chỗ và hiện cùng khối; bản nháp đặt tour lưu theo tour. Kịch bản demo bước 3b, FAQ `het-cho`. Chưa xem trên trình duyệt |
| 11 | Ghi chú pháp lý (`chore/legal-notice`) | Không ghi giấy phép, mã số thuế hay số đăng ký Bộ Công Thương giả; không đổi email | ✅ Xong, đã merge 13/12/2026: dòng "Đồ án chuyên ngành – sinh viên HUTECH…" ở footer, phiếu xác nhận in và vé điện tử; trang Về chúng tôi thêm mục "Nếu vận hành thật, SàiHành cần"; Chính sách riêng tư thêm bản nháp đặt tour (sessionStorage) và trợ lý Hành (gửi tin nhắn tới Gemini, không lưu) |
| 12 | Trang thống kê admin `/admin/thong-ke` (`feat/admin-stats`) | Chỉ BRANCH_MANAGER và ADMIN (STAFF 403); migration 024 chỉ thêm index | ✅ Xong, đã merge 13/12/2026: `GET /api/admin/stats` (doanh thu thuần = thu − hoàn, có thể âm; so với kỳ trước; theo ngày/tháng; theo trạng thái, kênh thanh toán; top tour; lịch 14 ngày tới dưới 30%; hoàn tiền chờ), trang có bộ lọc 7/30/90 ngày, khoảng ngày, dịch vụ, biểu đồ SVG kèm bảng số liệu, menu "Thống kê". Migration 024 và seed `002_demo_stats.sql` đã chạy DB local (đã thử chuỗi 000 → 001 → 002 → chạy lại 002). Test DB doanh thu (hoàn tiền, thanh toán trùng, phạm vi chi nhánh) qua với `SAIHANH_DB_TESTS=1`. Hạn chế: ngày hoàn = ngày tạo khoản hoàn. Kịch bản demo bước 10–11. Chưa xem trên trình duyệt |
| 13 | Ghi chú đặc biệt từng khách (`feat/passenger-notes`) | Migration 025 (gộp cột của việc 13–16); dữ liệu nhạy cảm | ✅ Xong, đã merge 13/12/2026: ô "Ghi chú (ăn chay, dị ứng, sức khỏe…)" tùy chọn từng khách ở `/dat-tour` (tối đa 200 ký tự, server gộp một dòng), hiện ở Xác nhận, trang đơn, danh sách đoàn và cột "Ghi chú" của Excel; Excel chống công thức (CSV/formula injection); không vào email, thống kê, trợ lý. Chính sách riêng tư và bảo vệ dữ liệu ghi rõ dữ liệu nhạy cảm, tự nguyện, xóa cùng đơn. Migration 025 đã chạy DB local; seed demo ghi chú cho DEMO-0005, 0006 |
| 14 | Lịch sắp đi chưa đủ khách (`feat/min-participants`) | Dùng lại `min_guests` (migration 015), không thêm cột | ✅ Xong, đã merge 13/12/2026: khung "Lịch sắp đi chưa đủ khách" trên `/admin` và `/admin/thong-ke` (7 ngày tới, lịch open/closed, chỉ đếm khách của đơn đã xác nhận, theo chi nhánh điều hành), link danh sách đoàn và trang lịch để Chốt đoàn / Hủy chuyến, không tự hủy; mục "Việc cần xử lý" dùng cùng số. `GET /api/tours/{id}` thêm `minGuests`; trang tour ghi "Cần tối thiểu N khách để khởi hành" (open, N > 1) hoặc "Đã chốt đoàn – chắc chắn khởi hành". Test DB: đơn giữ chỗ không tính, phạm vi chi nhánh, lịch đã chốt đoàn không báo. Chưa xem trên trình duyệt |
| 15 | Email nhắc trước khởi hành (`feat/departure-reminder`, `fix/reminder-safety`) | Cột của migration 025 | ✅ Xong, đã merge 13/12/2026: **mặc định tắt** (`Booking:ReminderEnabled` = `false`, chỉ bật trên máy demo bằng user-secrets vì DB local có thể chứa tài khoản người thật); khi bật, tác vụ nền mỗi giờ (và lúc khởi động) gửi email nhắc cho đơn tour đã xác nhận khởi hành từ ngày mai tới hôm nay + `Booking:ReminderDaysBefore` (mặc định 2, giờ VN, có nhắc bù), lịch không bị hủy; đúng một lần nhờ `reminder_sent_at` + UPDATE có điều kiện, gửi lỗi tới chủ tài khoản thì không đánh dấu. Email: tour, ngày đi, điểm/giờ tập trung (admin nhập khi tạo hoặc sửa lịch; thiếu thì "Nhân viên sẽ liên hệ báo điểm đón"), hotline, giấy tờ, link vé; không có ghi chú khách. Nút "Gửi nhắc thử" (chỉ ADMIN, gửi tới email của admin, ghi audit, không đánh dấu). Test DB: hai lượt quét chạy cùng lúc chỉ gửi 1 email, gửi lỗi không đánh dấu. Seed demo DEMO-0010 (khởi hành sau 2 ngày). Chưa gửi thử email thật, chưa xem trên trình duyệt |
| 16 | Khách thấy trạng thái lịch (`feat/departure-status-customer`) | Không đổi DB | ✅ Xong, đã merge 13/12/2026: `GET /api/bookings/me` và `/api/bookings/{id}` thêm `departureStatus`; một hàm dùng chung `departureStatusLabel` (có test) hiện "Đã chốt đoàn", "Đang diễn ra", "Chuyến đi đã hoàn tất" ở "Đơn của tôi" và trang đơn, chỉ khi đơn đã xác nhận hoặc hoàn tất. Seed demo DEMO-0011…0013 trên ba lịch `[DEMO]` riêng (reset xóa được); đã thử chuỗi 000 → 001 → 002 → 002 rồi reset trên DB local và khôi phục bản sao lưu. Chưa xem trên trình duyệt |
| 17 | Giao diện admin theo màu thương hiệu (`style/admin-brand`) | Chỉ CSS/token; JSX chỉ thêm logo và nút sáng/tối | ✅ Xong, đã merge 14/12/2026: admin dùng token của trang khách (bỏ bộ màu teal và mã màu gõ cứng), có chế độ tối và nút `ThemeToggle` trên thanh trên cùng, logo SàiHành đầu thanh menu; nút chính, menu đang chọn, đường chính biểu đồ màu thương hiệu. Token mới `--success`, `--danger`, `--info`, `--brand-on-dark`, `--chart-1…4`; badge trạng thái `.sh-badge--*` sửa cho cả trang khách (cảnh báo = nắng, lỗi = đỏ), mọi cặp chữ/nền ≥ 4.5:1. In trang admin: chỉ nội dung, trắng đen. Xem [theme.md](design/theme.md) mục "Trang quản trị" |
| 18 | Dữ liệu và kịch bản "Khoảnh khắc kỹ thuật" (`chore/demo-showcase`) | Không đổi nghiệp vụ, không đổi DB schema | ✅ 15/12/2026: seed demo 001 thêm lịch [DEMO] Du thuyền Hạ Long – Lan Hạ (SEA008) **còn đúng 1 chỗ** (đơn đoàn DEMO-0014) và lịch [DEMO] cùng tour 20 chỗ 2 ngày sau; seed in link cho bước (a), (c). Kịch bản demo mục 2b: giành chỗ cuối, lừa trợ lý, 404 ngoài phạm vi + nhật ký, chạy test. Test DB mới `LastSeatDatabaseTests` (hai khách cùng đặt chỗ cuối: đúng 1 đơn, 1 lần 409). 7 lớp test DB gom vào một collection xUnit chạy tuần tự (trước đó chạy song song thì hai test mượn cùng một lịch giẫm lên nhau); 7/7 qua 3 lượt liền, DB trả lại như cũ. `scripts/demo/run-tests.sh`: 942 + 357 test qua trong 43 giây (15/12/2026). Đã chạy seed 000 → 001 → 002 hai lượt trên DB local |
| 19 | Tài liệu "Các vấn đề kỹ thuật và cách giải quyết" (`docs/van-de-ky-thuat`) | Chỉ tài liệu, dùng cho báo cáo | ✅ 15/12/2026: [van-de-ky-thuat.md](van-de-ky-thuat.md), 10 vấn đề (bán trùng chỗ, giữ/nhả chỗ, VNPAY, hoàn tiền, phân quyền, nhật ký, trợ lý AI, email nhắc, giờ VN và tiền, bảo mật), mỗi vấn đề trỏ tới file/class và test thật; 3 sơ đồ Mermaid mới + dẫn sơ đồ 3 của diagrams.md; số liệu đo 15/12/2026 (942 + 357 test, 7 test DB, 129 route, 25 migration) |
| 20 | Làm đẹp trang chủ và trang chi tiết tour (`style/customer-polish`) | Chỉ CSS và bố cục nhỏ, không đổi API | ✅ Xong, đã merge 15/12/2026 (người dùng duyệt giao diện): khung đặt tour không cao quá màn hình, nội dung cuộn bên trong, nút "Đặt tour"/"Thêm vào giỏ" dính ở đáy khung, chừa chỗ cho cụm nút nổi ở màn 1024–1340px; nhãn ngày lễ đạt AA (4.25 → 5.61:1); bảng lịch khởi hành chữ 14px, ngày và giá không xuống dòng; trang chủ bỏ khoảng trắng kép giữa hai khối trơn liền nhau, điện thoại 48px giữa các khối; trang chi tiết dùng token cỡ chữ, bo góc, khoảng cách; giá màu thương hiệu ở mọi nơi và **sửa giá ở chế độ tối trượt AA** (2.6 → 6.6:1); bỏ chữ trùng "Không nhận đặt · Ngừng nhận khách"; thẻ tour chỉ hiện mã khi khách tìm theo mã (có test) |
| 21 | Cờ thanh toán mô phỏng (`feat/simulated-payment-flag`) | Từ đánh giá toàn diện 15/12/2026 (P1) | ✅ 15/12/2026: `Booking:SimulatedPaymentEnabled` mặc định tắt, Development bật sẵn; tắt thì `POST /api/bookings/{id}/pay` trả 403 `simulated_payment_disabled` và nút mô phỏng ẩn (`canPaySimulated`); xóa `SimulatedPaymentGateway` không dùng. Cách bật/tắt: [BAN-GIAO.md](BAN-GIAO.md) mục 3 |
| 22 | Ẩn 50 tour mẫu cũ (`chore/hide-legacy-tours`) | P2; sao lưu `.local/` trước | ✅ 15/12/2026: seed 014 chuyển TOUR001–050 sang `paused` (đã chạy DB local, còn 80 tour đang bán; không điểm đến nào mất hết tour). Tour ẩn không báo giá, không nhận đơn qua API (404, trước đó vẫn đặt được nếu gọi thẳng); đơn cũ vẫn mở được. Test DB mới `HiddenTourBookingDatabaseTests` |
| 23 | Sửa kịch bản demo (`docs/demo-script-fixes`) | P3 | ✅ 15/12/2026: bước 7 check-in đúng màn hình (lọc DEMO-0005, chọn khách, bấm check-in), điều kiện migration 025 + seed 014, backend Development, seed 006, thời tiết và bản đồ trang tour trong mục cần mạng |
| 24 | README, AGENTS.md, vnpay.md, ngày chốt 18/12 (`docs/readme-and-freeze-date`) | P4 | ✅ 15/12/2026: README 4 vai trò, lệnh macOS, link BAN-GIAO/kịch bản/van-de-ky-thuat/role-matrix, bỏ link `CLAUDE.md` không có trong repo; AGENTS.md và vnpay.md ghi VNPAY A–D đã xong; ngày chốt tính năng 18/12 ở mọi tài liệu |
| 25 | Trợ lý: lịch sử giả, thẻ lệch tháng (`fix/assistant-history-and-month`) | P5 | ✅ 15/12/2026: server che số tiền và phần trăm trong câu trả lời cũ do trình duyệt gửi lại (`MaskAmounts`), system prompt dặn không lấy con số từ lịch sử; `InRange` bỏ tour không có ngày trong khoảng khách hỏi. Câu đánh giá mới `attack-06`. 19 câu liên quan với Gemini thật: 17/19 trước, 17/19 sau (Gemini 503 nhiều lần), xem [assistant-eval-report.md](testing/assistant-eval-report.md) |
| 26 | Hộp lỗi/thành công trang đăng nhập ở chế độ tối (`fix/auth-dark-mode`) | P6 | ✅ 15/12/2026: `auth.css` dùng token `--danger`/`--danger-bg`, `--success`/`--success-bg` thay mã màu cứng (trước đây là hộp sáng trên nền tối); tương phản sáng 5.58 và 4.53:1, tối 5.53 và 6.25:1 |
| 27 | Tên khách sạn mẫu (`chore/hotel-names`) | N3; sao lưu `.local/` trước | ✅ 15/12/2026: seed 015 bỏ tiền tố "TravelHub" ở 100 khách sạn và đối tác, "Ocean" ở 10 nơi không có biển (Đà Lạt, Sa Pa, Hà Giang…) thành "Lotus"; giữ "(DEMO)". Đã chạy DB local (chạy lại không đổi gì); seed demo đọc tên lúc chạy nên reset vẫn đúng |
| 28 | Nhật ký khi xem/tải danh sách đoàn (`feat/manifest-audit`) | N4 | ✅ 15/12/2026: `departure.manifest_view`, `departure.manifest_export` ghi người xem, lịch, số khách (không ghi nội dung) trước khi trả dữ liệu; thay dòng log cũ khi xuất Excel. Thêm nhãn thiếu `booking.invoice` ("Hóa đơn VAT") ở bộ lọc Nhật ký; test frontend đối chiếu mọi hành động của server với nhãn. Test DB `ManifestAuditDatabaseTests` |
| 29 | Hoàn thành lịch thì hoàn tất đơn (`feat/complete-departure-bookings`) | N2 | ✅ 15/12/2026: `DepartureCompletion`: chuyển lịch sang `completed` và mọi đơn `confirmed` của lịch sang `completed` trong một transaction, audit `booking.complete` từng đơn; đơn khác giữ nguyên. Test DB `DepartureCompletionDatabaseTests` (kể cả hai người cùng bấm: lần sau không đổi gì) |
| 30 | Số chỗ thật (`chore/real-reserved-seats`) | N8; sao lưu `.local/` trước | ✅ 15/12/2026: seed 016 hạ `reserved_seats` của 492 lịch tour SH-* (seed 010 ghi "đã bán giả lập", 68 lịch hiện "còn 1–4 chỗ" không có đơn) về đúng số chỗ của đơn thật; chạy lại không đổi gì. Đã thử chuỗi reset demo 000 → 001 → 002 sau seed 016 (không lỗi, số chỗ vẫn khớp đơn) rồi khôi phục bản sao lưu. Kịch bản bước 3b dùng hai lịch [DEMO] SEA008 |
| 31 | Trang vé máy bay (`style/flights-page`) | N5 | ✅ 15/12/2026: `flights.css`, `flight-deals.css` bỏ dạng nén (một quy tắc một dòng, nội dung CSS không đổi); ✈ ✓ ▶ ❚❚ thay bằng `Icon` (thêm `play`, `pause`); sửa tương phản chế độ tối: tab và chip đang chọn (chữ trắng trên xanh nhạt 1.8:1 → 9.8:1), nhãn "Xác nhận ngay" (3.6:1 sáng / 1.8:1 tối → 5.35 / 9.7:1). `flight-deals.css` không cần media query (lưới `auto-fill`, chip tự xuống dòng). Chưa xem trên trình duyệt |
| 32 | Lint sạch, gộp code trùng (`refactor/lint-and-duplicates`) | N7 | ✅ 15/12/2026: frontend 44 → 0 cảnh báo lint (gói dòng dữ liệu, `Icon` đưa bảng hình ra ngoài hàm, `policies.ts` tách `terms.ts`); backend: một `DepartureStatus` (6 trạng thái, `Features/Tours`) thay hai bản khác nhau, một `ClientIp.Of` thay hai bản (rate limit nay gộp địa chỉ IPv4-mapped), xóa `StaffScope.cs` rỗng. Không đổi hành vi |

**Phân công**

| Người | Phần việc |
|---|---|
| Nhi | Admin và tính năng (các việc 1–8) |
| Hải | Kiểm thử, test case, chương Kiểm thử |
| Bảo | Use case, ERD, sơ đồ tuần tự, chương Phân tích – Thiết kế |

**Ngoài phạm vi (ghi vào phần Hướng phát triển của báo cáo):**

- Ảnh 360°; theo dõi giá vé; đa ngôn ngữ.
- Chọn phương tiện (xe khách hoặc máy bay) cho cùng một hành trình tour, giá theo phương tiện.
- Đánh giá sau chuyến đi: chỉ khách có đơn tour đã hoàn tất mới được đánh giá (mỗi đơn một lần), nhân viên kiểm
  duyệt trước khi hiện, trang tour hiện điểm trung bình; sau đó AI tóm tắt các đánh giá đã duyệt (10.2). Bảng
  `reviews` đã có từ migration 001.
- Đặt cọc tour rồi thanh toán phần còn lại trước ngày khởi hành (nhắc hạn, tự hủy khi quá hạn).
- Điều hành tour: phân công hướng dẫn viên, đặt xe và nhà hàng cho từng lịch khởi hành.
- Vé máy bay: đổi chuyến, mua thêm hành lý ký gửi sau khi đã đặt.
- Khách sạn: xử lý khách không đến nhận phòng (no-show) và phí phát sinh.
- Khách sạn theo mô hình quỹ phòng (allotment) theo hợp đồng, giữ phòng như vé deal, thay cho báo giá chờ xác nhận.
- Hạn chờ cho đơn khách sạn và vé: tác vụ nền tự hủy đơn quá N giờ ở `awaiting_supplier`/`awaiting_payment` (hiện
  đơn có thể chờ mãi, Dashboard chỉ đếm số đơn quá hạn).
- Bổ sung đầy đủ `docs/architecture/api.md` (khoảng 25 route quản trị, VNPAY, nhân viên, nhật ký còn thiếu).

**Nhánh (11/12/2026):** mọi nhánh của đợt này đã merge vào `main`, gồm `fix/search-focus-ring` (ô tìm kiếm chỉ hiện
viền focus khi dùng bàn phím) và `feat/back-to-top` (nút "Lên đầu trang"); sau đó thêm `fix/search-ring-specificity`
và `fix/search-ring-all` (áp dụng cho mọi ô tìm kiếm phía khách).

**Nhánh (13/12/2026):** `feat/nearby-departures`, `chore/legal-notice`, `feat/admin-stats` đã merge vào `main`.
Việc 13–16 (`feat/passenger-notes`, `feat/min-participants`, `feat/departure-reminder`,
`feat/departure-status-customer`) đã merge. Không còn nhánh nào chưa merge.

---

## Tuần 6 — 16–22/11/2026

**Chủ đề:** Hoàn thiện trang chi tiết tour · VNPAY hoàn chỉnh · Email xác nhận

| # | Việc | File chính | Trạng thái |
|---|---|---|---|
| 6.1 | Trả ảnh thực từ `tour_images` trong `GET /api/tours/{id}` | `TourRepository`, `TourDtos`, `TourService` | ✅ Đã code (rà lại 24/11/2026) |
| 6.2 | Trả danh sách bao gồm/không bao gồm từ `tour_inclusions` | `TourRepository`, `TourDtos`, `TourService` | ✅ Đã code (rà lại 24/11/2026) |
| 6.3 | Frontend hiển thị ảnh thực + section bao gồm/không bao gồm | `TourDetail.tsx`, `TourInclusions.tsx`, `services/tours.ts`, `types/tour.ts` | ✅ Đã code (rà lại 24/11/2026) |
| 6.4 | VNPAY Part C — endpoint IPN + verify-return + tests | `VnPayEndpoints.cs`, `ServiceRegistration.cs` | ✅ Đã code 30/11/2026 (kèm `POST /api/bookings/{id}/pay/vnpay`); đã chạy sandbox thật 07/12/2026 qua trang return (việc 6); IPN chưa chạy thật vì cần URL công khai |
| 6.5 | VNPAY Part D — nút VNPAY trong PaymentPanel, trang `/payment/result` | `PaymentPanel.tsx`, `payment/result/page.tsx` | ✅ Đã code 30/11/2026; đã thử với sandbox thật 07/12/2026 (thẻ NCB, việc 6) |
| 6.6 | Email xác nhận sau khi tạo đơn tour (hold) | `BookingService.cs`, `BookingEmail.cs`, `BookingEmailNotifier.cs` | ✅ Đã code 30/11/2026; đã kiểm 11/12/2026: email đơn hàng tới hộp thư thật |
| 6.7 | Email xác nhận sau khi thanh toán (confirmed) | `BookingPaymentService.cs`, `BookingEmail.cs` | ✅ Đã code 30/11/2026; đã kiểm 11/12/2026: email thanh toán tới hộp thư thật |
| 6.8 | Dịch vụ cộng thêm (vé tham quan, thuê xe, visa, tour đoàn): menu, trang `/dich-vu/<slug>`, form yêu cầu tư vấn không cần đăng nhập, quản trị `/admin/service-requests`. Migration 012 | `Features/ServiceRequests/`, `012_service_requests.sql`, `components/services/` | ✅ Xong: trang `/dich-vu/[slug]` và `/admin/service-requests` đã có; migration 012 đã chạy (kiểm 11/12/2026 trên DB local) |

---

## Tuần 7 — 23–29/11/2026

**Chủ đề:** Nghiệp vụ nâng cao cho tour

| # | Việc | File chính | Trạng thái |
|---|---|---|---|
| 7.1 | Giá em bé (infant): thêm `baby_price` vào `tour_departures`, DTO, pricing | migration, `TourDtos`, `BookingPricing`, `TourBookingPanel.tsx` | ✅ Đã code 30/11/2026 (migration 018 `infant_price`, đã chạy): em bé dưới 2 tuổi, không chiếm chỗ, tối đa 1/người lớn, bắt buộc ngày sinh; lịch không có giá em bé thì không nhận em bé |
| 7.1b | **Nhớ khi làm 7.1:** giỏ hàng cũng phải có em bé. Migration mới thêm `infant_count` (và `infant_price_seen`) vào `cart_items` (bảng tạo ở migration 013); cập nhật CHECK tổng khách; `CartChoice`/`CartItemDto`/`GuestCartItem`, `CartRules.Status` (so giá em bé) và `Subtotal`; frontend `types/cart.ts`, `cart-rules.ts` (kiểm tra dòng localStorage, link "Đặt ngay" thêm `infants=`), `TourChoiceFields`, `CartItemCard`; dòng giỏ cũ trong localStorage không có trường này → coi là 0 | migration mới, `Features/Cart/*`, `components/cart/*`, `lib/cart-rules.ts` | ✅ Đã code 30/11/2026 cùng migration 018; dòng giỏ cũ trong localStorage đọc là 0 em bé |
| 7.2 | Chính sách hủy tính phí thật — sửa R1: logic `CloseAsync` tính refund theo ngày (thay hardcoded text) | `BookingLifecycle.cs`, `TourDetail.tsx` | ✅ Đã code 30/11/2026 (migration 019, đã chạy): khách tự hủy tour đã thanh toán đến hết ngày trước ngày đi, phí theo `Booking:CancellationTiers` (mặc định Mẫu A), ghi `refunds`; lịch/giá phòng "giá ưu đãi" không hoàn tiền. Nút "Đã hoàn" (bắt buộc mã giao dịch hoàn VNPAY) và "Hoàn thất bại" (bắt buộc lý do) trong trang đơn admin, dành cho quản lý chi nhánh và admin, có ghi nhật ký: đã code 01/12/2026 |
| 7.3 | Thông tin liên hệ khi đặt hộ — form nhập tên/SĐT/email riêng thay vì đọc từ session | `TourBookingPanel.tsx`, `BookingDtos`, validator | ✅ Đã code 30/11/2026 (migration 020, đã chạy): tour, khách sạn, vé; tên + SĐT bắt buộc, email tùy chọn; email gửi cả người đặt và người liên hệ |
| 7.4 | Lịch chọn ngày khởi hành: hiển thị ngày lễ VN (âm/dương) | `DepartureTable.tsx`, `tour-display.ts` | ✅ Xong 01/12/2026: bộ lọc ngày ở `/tours` đã dùng `MonthCalendar` (âm lịch + ngày lễ); bảng lịch khởi hành ghi "Dịp …" và thêm ngày âm cho ngày đi, ngày về. Không làm `DepartureCalendar` riêng |
| 7.5 | Quên mật khẩu — OTP email đặt lại mật khẩu. **Đã code (21/11/2026), migration 014 đã chạy:** `/quen-mat-khau`, mã OTP theo mục đích `reset_password` (10 phút, sai 5 lần hủy, 60 giây/lần, tối đa 5 mã/giờ), cùng một thông báo dù email có tồn tại hay không, đổi mật khẩu xong đăng xuất các phiên cũ; kèm lưu `terms_accepted_at` và màn hình "Hoàn tất đăng ký" | `AuthEndpoints.cs`, `PasswordResetService.cs`, `TermsAcceptedAuthorization.cs`, frontend | ✅ Xong; migration 014 đã chạy (kiểm 11/12/2026 trên DB local) |

---

## Tuần 8 — 30/11–6/12/2026

**Chủ đề:** Tìm kiếm · Admin tour

| # | Việc | File chính | Trạng thái |
|---|---|---|---|
| 8.1 | Lọc tour phía backend: `q`, `destinationId`, `minDays`, `maxDays`, `dateFrom`/`dateTo` (khoảng ngày khởi hành), `maxPrice`, `sort` + phân trang **offset** (đã có; bỏ ý định cursor vì danh mục nhỏ và cần nhảy trang, sắp xếp theo giá). `region` xếp ưu tiên, không lọc bỏ | `TourRepository`, `TourSearchRules`, `TourSearchSql`, `services/tours.ts` | ✅ Xong 24/11/2026: `/tours` lọc, sắp xếp, chia trang ở server, thêm `departureRegion` ("Khởi hành từ"); bộ sưu tập theo mùa vẫn lọc trong trang (danh sách ngắn) |
| 8.2 | Tìm kiếm nhanh: không dấu, gợi ý khi gõ (`/api/tours/suggest?q=`) | `TourRepository`, `TourEndpoints`, `HeaderSearch.tsx` | ✅ Xong 24/11/2026: ô tìm kiếm ở header gợi ý điểm đến và tour, dùng được bằng bàn phím |
| 8.3 | Admin: tạo/sửa tour, quản lý lịch khởi hành (departures) | `AdminTourService.cs`, `/admin/tours/`, `/admin/departures/` pages | ✅ Đã code (rà lại 24/11/2026) |
| 8.4 | Admin: quản lý ảnh tour (upload URL hoặc gắn link) | `AdminTourService.cs`, `TourImagesEditor.tsx` (trong trang sửa tour) | ✅ Đã code (rà lại 24/11/2026) |
| 8.5 | Trang danh sách đơn cho staff: lọc theo status, loại dịch vụ | `/admin/bookings/page.tsx`, `AdminBookingsPage.tsx` | ✅ Đã code (rà lại 24/11/2026) |

---

## Tuần 9 — 7–13/12/2026

**Chủ đề:** Vé máy bay deal · Khách sạn

| # | Việc | File chính | Trạng thái |
|---|---|---|---|
| 9.1 | Hoàn thiện vé deal (tiếp từ commit c84bb70 wip): allotment, giữ ghế, giá theo hạng vé | `FlightEndpoints`, `BookingService`, deal seed | ✅ Rà 01/12/2026: đã có từ trước (migration 010, giữ ghế `Booking:DealHoldMinutes`, tác vụ nền trả ghế dùng chung `hold_expires_at`, mỗi báo giá có hạng vé riêng) |
| 9.2 | Trang khách sạn: lọc theo thành phố, ngày check-in/out, loại phòng | `HotelEndpoints`, `hotels/page.tsx` | ✅ Đã code 01/12/2026: lọc, sắp xếp, phân trang ở server (`HotelSearchRules`, `HotelSearchSql`); có ngày ở thì giá theo đúng các đêm và ẩn khách sạn không có giá; "loại phòng" = đủ chỗ cho số khách/phòng (`max_guests`); 01/12/2026: trang chi tiết và trang đặt phòng cũng tính giá theo ngày ở (`GET /api/hotels/{id}?checkIn…`) |
| 9.3 | Gợi ý tour/KS/vé kèm câu giải thích (không dùng AI — dựa trên tag, điểm đến, mùa) | `SuggestionService.cs`, `RecommendedSection.tsx` | ✅ Xong (PR #8): gợi ý tour trên trang tour |

---

## Tuần 10 — 14–20/12/2026

**Chủ đề:** AI · Infrastructure

| # | Việc | Ghi chú |
|---|---|---|
| 10.1 | Chatbot AI: tìm tour bằng câu tự nhiên, tư vấn chính sách, lên lịch trình từ dữ liệu thật | ✅ Xong 06/12/2026: trợ lý Hành (Gemini + tool calling), xem [ai-assistant.md](setup/ai-assistant.md) |
| 10.2 | **Có thì tốt:** AI tóm tắt đánh giá tour (nếu có rating) | Chỉ làm sau chatbot bản đầu và khi có rating đủ tin cậy; xem [kế hoạch tính năng tạo dấu ấn](architecture/signature-features.md) |
| 10.3 | docker-compose: MySQL 8 local thay cho Aiven | `docker-compose.yml`, `.env.example` — ✅ Đã code 01/12/2026: MySQL 8.4 trên `127.0.0.1:3307`, TLS bằng CA riêng của máy (`database/local/make-certs.sh`) để backend giữ `VerifyFull`; lần đầu tự chạy mọi migration + seed (`database/local/init-db.sh`). Hướng dẫn: `docs/setup/database.md` |
| 10.4 | **Chuyển DB khỏi Aiven free tier trước 21/12** | Export → import MySQL local/cloud khác |
| 10.5 | **Deploy: cấu hình lại `KnownProxies`** — backend chỉ tin `X-Forwarded-For` từ loopback (Next.js cùng máy). Nếu proxy/Next.js/load balancer nằm ở máy khác, thêm IP của nó vào `ForwardedHeadersOptions.KnownProxies`; nếu không, rate limit theo IP sẽ gộp mọi khách thành một IP | `SecurityRegistration.cs` (`ConfigureForwardedHeaders`) |
| 10.6 | Bản demo công khai qua Cloudflare Quick Tunnel (`deploy/online-demo`) | ✅ 21/12/2026, đã chạy thử qua tunnel bằng curl: health và API qua link công khai, nút Google ẩn (`clientId: null`), cookie có Secure (local không), rate limit theo IP khách (XFF giả bị bỏ qua, 429 sau 20 lần), IPN công khai trả `97` khi không có chữ ký. Chưa thử trên điện thoại và chưa thanh toán VNPAY thật qua tunnel. `scripts/demo/public-demo.sh` (tunnel + backend với biến môi trường, DB riêng `saihanh_public` tạo bằng `init-public-db.sh`), cờ `PublicDemo:TrustForwardedProto`, `Ai:ChatsPerMinute` / `Ai:GlobalChatsPerMinute`, dòng "Bản demo đồ án" ở chân trang khi chạy trên `*.trycloudflare.com`, `backend/Dockerfile`. Không dùng cloud: Azure bị loại (không dùng được dịch vụ Microsoft), Render free chặn SMTP. Xem [deploy.md](setup/deploy.md) |

---

## Sửa nghiệp vụ phân hệ quản trị (26/12/2026)

Mỗi đợt một nhánh, nối tiếp nhau; báo cáo tổng ở [report-biz-1-5.md](report-biz-1-5.md). Đợt 6 theo [plan-biz-6.md](plan-biz-6.md), báo cáo ở [report-biz-6.md](report-biz-6.md).

| Đợt | Nhánh | Nội dung | Trạng thái |
|---|---|---|---|
| 1 | `fix/biz-1-quick` | Điều kiện đơn tour (giữ chỗ N phút, xác nhận khi thanh toán); nhãn "Đảm bảo khởi hành" (vẫn bán) và "Chốt danh sách / Ngừng bán"; đảm bảo khởi hành khi chưa đủ khách đã thanh toán phải có lý do (kiểm cả trong UPDATE); mọi truy vấn bán nhận `open` và `guaranteed`; khóa sửa lịch `in_progress`/`completed`/`cancelled` (409, kiểm cả trong UPDATE); Dashboard dùng doanh thu thuần như Thống kê | ✅ |
| 2 | `fix/biz-2-sales-cutoff` | Migration 026 `tour_departures.sales_close_days` (mặc định 2, 0–30); chỉ bán khi `departure_date − hôm nay > sales_close_days` ở mọi truy vấn bán (một hằng `DepartureSales.OnSaleSql`) và trong câu UPDATE giữ chỗ; ô "Hạn chót nhận khách" ở form tạo/sửa/tạo hàng loạt; trang tour ghi "Nhận khách đến hết ngày dd/MM/yyyy" | ✅ |
| 3 | `fix/biz-3-partner-orders` | Migration 027 `bookings.payment_due_at`; nhân viên xác nhận đối tác thì đơn có hạn thanh toán (`Booking:PartnerPaymentHours`, mặc định 24 giờ), quá hạn tác vụ nền hủy đúng một lần (khóa dòng + compare-and-set); email "Đối tác đã xác nhận – mời thanh toán trước …" và "Đối tác từ chối"; hủy đơn chưa thanh toán và từ chối phải có lý do 5–500 ký tự (audit + email) | ✅ |
| 4 | `fix/biz-4-departure-changes` | Đổi điểm/giờ tập trung của lịch có khách đã thanh toán: sau khi lưu, gửi email cho từng đơn `confirmed` (ngoài transaction, lỗi gửi chỉ ghi log); form sửa lịch cảnh báo "Sẽ gửi thông báo cho N khách đã thanh toán". Check-in chỉ mở khi lịch `guaranteed`, `closed` hoặc `in_progress` (kiểm cả trong câu SQL khóa hành khách); seed demo đưa lịch check-in (+1) và nhắc khởi hành (+2) sang "Chốt danh sách" | ✅ |
| 5 | `fix/biz-5-refunds` | Migration 028 (người tạo/xử lý khoản hoàn, `policy_amount`, `retry_of_refund_id`); "Tạo lại khoản hoàn" cho khoản thất bại (một lần, liên kết khoản cũ, audit), tổng tiền hoàn không vượt số đã thu (khóa dòng thanh toán trong transaction); khoản hoàn miễn/giảm phí so với bảng phí: người đánh dấu đã hoàn phải khác người tạo (403, UPDATE kiểm lại); hàng đợi và trang đơn hiện người tạo, người xử lý và khoản tạo lại | ✅ |
| 6a | `fix/biz-6a-tour-snapshot` | Lịch trình và bao gồm/không bao gồm lưu vào snapshot đơn lúc đặt (trong transaction giữ chỗ); trang đơn, vé, email nhắc khởi hành đọc từ đơn; đơn cũ đọc chương trình hiện hành, ghi "Chương trình hiện hành" | ✅ |
| 6b | `fix/biz-6b-partial-cancel` | Migration 029; "Hủy bớt khách" đơn tour đã thanh toán (chỉ nhân viên): báo giá theo bảng phí trên phần bị hủy, trả chỗ, cập nhật số khách/dòng giá, khoản hoàn, tăng `version` vé, `booking_changes` + audit, email; khách thấy "Lịch sử thay đổi" | ✅ |
| 6c | `fix/biz-6c-date-change` | Migration 030; "Đổi ngày khởi hành" (chỉ nhân viên): chỉ sang lịch cùng tour giá không cao hơn, phí 0% / 10% / không cho dưới 7 ngày (`Booking:DateChangeTiers`), khóa hai lịch theo id tăng dần rồi mới khóa đơn, giữ chỗ lịch mới có điều kiện, khoản hoàn chênh lệch, tăng `version` vé (QR cũ bị check-in từ chối), `booking_changes` + audit, email; admin có danh sách lịch (lịch đắt hơn hiện mờ kèm lý do) | ✅ |

## Trợ lý AI cho từng vai trò quản trị (26/12/2026)

Chỉ đọc và soạn nháp, phạm vi lấy từ phiên đăng nhập; thiết kế ở [admin-assistant.md](architecture/admin-assistant.md).

| Phần | Nhánh | Nội dung | Trạng thái |
|---|---|---|---|
| 0 | `feat/ai-0-foundation` | Thống nhất thứ tự khóa (hủy bớt khách khóa lịch trước đơn, test đồng thời với đổi ngày); nền trợ lý: registry công cụ theo vai trò, `POST /api/admin/assistant/chat`, dự phòng theo quy tắc khi không có Gemini, khung chat bên phải với câu gợi ý theo vai trò và thẻ liên kết | ✅ |
| 1 | `feat/ai-1-manager` | Công cụ chỉ đọc theo phạm vi: `departures_needing_attention`, `pending_refunds`, `partner_orders_overdue`, `sales_summary` (cùng công thức Thống kê), `booking_lookup`; công cụ báo lỗi đầu vào thì model đọc lỗi thay vì hỏng lượt; "Bản tin hôm nay" trên Dashboard (quy tắc xếp ưu tiên, model chỉ tóm tắt, có dự phòng) | ✅ |
| 2 | `feat/ai-2-staff` | "Soạn nháp bằng AI" trên trang yêu cầu dịch vụ (tối đa 3 lịch còn nhận khách qua `tour_options`, đúng giá/ngày) và trang đơn (tóm tắt trạng thái, bước tiếp, hạn thanh toán, ghi chú, thay đổi); ô sửa được + nút sao chép, không tự gửi; bản nháp có số tiền/ngày không có trong kết quả công cụ bị thay bằng bản nháp theo mẫu | ✅ |
| 3 | `feat/ai-3-admin` | Công cụ `audit_anomalies` (chỉ ADMIN) và trang "Rà soát": hoàn tiền vượt bảng phí theo người tạo, sửa giá/điểm tập trung lịch đã có khách, hủy hàng loạt, thao tác ngoài giờ, khóa tài khoản/đổi quyền, đổi ngày miễn phí nhiều lần; mức độ, dòng bằng chứng, liên kết; tóm tắt AI bị bỏ nếu buộc tội hoặc bịa số | ✅ |
| 4 | `feat/ai-4-eval` | Bộ đánh giá 40 câu (14/13/13 theo vai trò, 16 câu tấn công) chạy tự động với provider giả (41/41) và script Gemini thật chạy tay (chưa chạy: cần mật khẩu demo); header `X-Assistant-Tools` cho chat quản trị ở Development | ✅ |
| 5 | `feat/ai-5-eval-fixes` | Sửa theo eval Gemini thật lần 1 (33/39): ghi nhận công cụ đã chạy kể cả khi báo lỗi; câu có mã đơn mà model không tra thì hỏi lại một lần rồi server tự tra theo phạm vi; câu eval nhân viên đổi sang đơn trong phạm vi HN (+1 câu đơn ngoài phạm vi); mở rộng tiêu chí từ chối | ✅ |

## Dự báo số khách cho từng lịch khởi hành (26/12/2026)

Từ nhánh `feat/ai-5-eval-fixes`. Lý thuyết ở [forecast-theory.md](forecast-theory.md), đánh giá ở
[forecast-evaluation.md](forecast-evaluation.md), báo cáo ở [report-forecast.md](report-forecast.md).

| Phần | Nhánh | Nội dung | Trạng thái |
|---|---|---|---|
| 1 | `feat/fc-1-data-model` | Migration 031 (`departure_booking_history`, `departure_forecasts`); seed lịch sử mô phỏng 24 tháng (chỉ `saihanh_public`); đường cong đặt chỗ thật từ `payments.paid_at`; 3 phương pháp (naive, additive pickup, pickup × mùa vụ SSA), khoảng 10–90%, rủi ro thiếu khách | ✅ |
| 2 | `feat/fc-2-evaluation` | Backtest rolling-origin (mốc 30/14/7 ngày), MAE/RMSE/MAPE, độ phủ 10–90%, precision/recall thiếu khách; pickup thắng ở mốc 30 và 14 ngày, mùa vụ hòa ở mốc 7 ngày; lệnh chạy lại có cờ `SAIHANH_FORECAST_EVAL=1` | ✅ |
| 3 | `feat/fc-3-ui` → `dev` | Tác vụ nền mỗi đêm (2:00 giờ VN, chạy bù khi khởi động) và "Tính lại" cho ADMIN (audit); API chi tiết + bộ lọc `atRisk`; cột "Dự báo" và lọc "Nguy cơ thiếu khách" ở `/admin/departures`; biểu đồ đường cong đặt chỗ `/admin/departures/[id]/du-bao`; thẻ Dashboard 14 ngày; tool AI `departure_forecasts` (quản lý, trong bản tin) + 2 câu eval | ✅ |

## Đặt cọc 50% cho tour (27/12/2026)

Trên nhánh `dev`, đã merge vào `main` (PR #25). Báo cáo ở [report-deposit.md](report-deposit.md).

| Việc | Nội dung | Trạng thái |
|---|---|---|
| Migration 032 | `bookings.payment_plan`, `deposit_amount`, `balance_due`, `balance_due_at`, `balance_reminder_sent_at`, `order_value`; `payments.purpose`; `audit_logs.actor_user_id` cho phép NULL (thao tác của hệ thống) | ✅ Đã áp cả `saihanh_public` và `saihanh_db` (27/12, sao lưu ở `.local/`) |
| Nghiệp vụ | Cọc 50% khi còn ≥ 15 ngày (không cho lịch giá ưu đãi); xác nhận và giữ chỗ chắc chắn; phần còn lại trả bằng giao dịch VNPAY mới (hoặc mô phỏng) đến hết ngày khởi hành − 7; không vé QR, không check-in khi còn nợ; nhắc một lần trước hạn 2 ngày; quá hạn tác vụ nền tự hủy theo chính sách hủy, trả chỗ, hoàn phần vượt phí, ghi audit hệ thống | ✅ |
| Công thức chung | Phí = % × giá trị phần bị hủy; khách phải trả = tổng mới + phí; thừa thì hoàn, thiếu thì còn nợ; hủy cả đơn không đòi thêm. Đơn trả hết giữ nguyên kết quả cũ (test cũ không đổi) | ✅ |
| Giao diện | Chọn "Trả hết / Đặt cọc 50%" ở bước Xác nhận; trang đơn: Đã trả / Còn lại / Hạn trả + "Thanh toán phần còn lại"; admin: cột "Đã thu / Còn nợ", lọc "Sắp đến hạn trả", "Quá hạn", lịch sử thanh toán; Thống kê: "Còn phải thu"; điều khoản và chính sách hủy | ✅ (chưa xem trên trình duyệt) |
| Sửa hoàn tiền sau thay đổi | Mọi đơn (kể cả trả hết) tính phí và hoàn trên giá trị còn lại (`order_value`, NULL thì lấy `total`); phí đã giữ ở lần trước không bị trả lại; tổng hoàn không vượt số đã thu. Test: hủy bớt khách rồi hủy cả đơn; đổi sang lịch rẻ hơn (hoàn chênh lệch ngay) rồi hủy | ✅ |

---

## Sửa lỗi sau đợt thử bản demo công khai (28/12/2026)

Bạn bè thử qua `scripts/demo/public-demo.sh`. Sửa trên nhánh `dev`, mỗi lỗi một commit, đã push, chưa merge vào `main`. Bản demo công khai đang chạy vẫn là bản cũ: cần `npm run build` rồi chạy lại script.

| Lỗi | Nguyên nhân và cách sửa | Trạng thái |
|---|---|---|
| Trợ lý vận hành làm sập cả trang (mọi vai trò) | Chrome 159 trả Promise từ `scrollIntoView()`; effect cuộn trả thẳng giá trị đó nên React gọi nó như hàm dọn dẹp và ném lỗi. Sửa effect; panel có error boundary riêng ("Trợ lý tạm thời không trả lời được"); thêm test API lỗi, thiếu trường và một test chặn effect trả về lệnh cuộn | ✅ Tái hiện và kiểm lại trên Chrome |
| SePay báo "Hệ thống đang gián đoạn" | Chưa cấu hình SePay thì backend trả 503. Chi tiết đơn thêm `canPaySePay` (đủ khóa SePay và trả toàn bộ); không có thì ẩn nút. `public-demo.sh` không cấp SePay nên bản công khai ẩn nút | ✅ (thêm test DB) |
| Ô tick "Tôi đặt hộ người khác", "Xuất hóa đơn VAT" vỡ bố cục | Luật chung `.sh-hotels input` (khách sạn) và `.sf label` (vé máy bay) đè lên `.sh-check`; hai luật này nay bỏ qua ô tick. Khối hóa đơn VAT có card riêng ở form khách sạn, vé, tour. Sửa thêm: ô liên hệ ở form tour tràn ngang trên điện thoại (`.sh-field` một cột co được) | ✅ Đã xem sáng/tối, desktop 1400px, điện thoại 390px |
| Nút Đăng xuất của admin khó thấy | Menu tài khoản ở góc phải header admin (tên · vai trò → "Đăng xuất"), dùng được bằng bàn phím; giữ nút ở thanh bên. Chữ "Đăng xuất" (cả menu phía khách) đổi sang `--focus-brand`, đạt AA ở cả hai giao diện (cũ: 2.9:1 ở giao diện tối) | ✅ |

Kiểm tra cuối: backend 1220 test qua (40 bỏ qua), frontend 405/405, lint, tsc, build sạch.

---

## Quản trị doanh thu: hạng giá (28/12/2026)

Trên nhánh `dev`, chưa merge `main`. Lý thuyết, thí nghiệm Monte Carlo và kết quả ở
[revenue-management.md](research/revenue-management.md).

| Lượt | Nội dung | Trạng thái |
|---|---|---|
| A | Quy tắc Littlewood và EMSR-b (mức bảo vệ lồng nhau, làm tròn có hiệu chỉnh liên tục); mô phỏng Monte Carlo so FCFS, Littlewood, EMSR-b và "biết trước" (cùng số ngẫu nhiên, khoảng tin cậy 95%) | ✅ |
| A2 | Chính sách "EMSR-b tính lại" ở K mốc theo thời điểm khách đến, so với EMSR-b tĩnh | ✅ |
| B | Migration 033 (`departure_fare_classes`, `bookings.fare_class`); 3 hạng mặc định (tiêu chuẩn 100%, tiết kiệm 85% đến 14 ngày, siêu tiết kiệm 70% đến 30 ngày; áp cho người lớn và trẻ em, làm tròn 1.000 đ); mức bảo vệ tính lại sau mỗi lần dự báo; đặt tour theo hạng (giữ chỗ có khóa, hạng đổi thì 409 `fare_class_changed`); trang tour và `/dat-tour` hiện giá theo hạng; admin xem phân bổ từng lịch, nhãn "Đang giữ chỗ cho giá cao", thẻ Dashboard, tool AI `departure_fare_plan`. Giỏ hàng và thẻ danh sách tour giữ giá tiêu chuẩn | ✅ Tắt mặc định; bản demo công khai bật |
| Sửa | Migration 034: dự báo lưu thêm nhu cầu chưa kẹp theo sức chứa (`demand`, `demand_low`, `demand_high`) và kế hoạch hạng giá dùng số này; đổi ngày sang lịch bán theo hạng (test DB); trang đơn của khách và nhân viên hiện hạng giá. Lịch demo #1283, #1284 trên `saihanh_public` | ✅ |

## Trả lời khách trong Yêu cầu dịch vụ (29/12/2026)

Trên nhánh `dev`, chưa merge `main`. Không làm chat thời gian thực.

| Phần | Nội dung | Trạng thái |
|---|---|---|
| Migration 035 | `service_requests.user_id` (yêu cầu gửi khi đã đăng nhập), bảng `service_request_messages` tách khỏi ghi chú nội bộ (người gửi, nội dung ≤ 2.000 ký tự, trạng thái email, đã đọc) | ✅ Đã áp `saihanh_public` (sao lưu ở `.local/`); **chưa áp `saihanh_db`** |
| Nhân viên | Khối "Trả lời khách": bản nháp AI chỉ đổ vào ô, người sửa rồi bấm "Gửi trả lời"; lưu tin, ghi audit, "Mới" sang "Đã liên hệ", email có mã yêu cầu; email lỗi thì tin vẫn lưu, cảnh báo và nút "Gửi lại"; danh sách có huy hiệu "Khách trả lời mới". Giữ quyết định Q3: hàng đợi chung, mọi nhân viên thấy | ✅ |
| Khách | `/yeu-cau-cua-toi` (danh sách, chi tiết, trả lời lại), chỉ yêu cầu của chính mình (khác: 404), không có ghi chú nội bộ; chấm đỏ ở menu tài khoản, mở yêu cầu thì tính là đã đọc. Khách chưa đăng nhập chỉ nhận email, trả lời qua hotline | ✅ |
| Kiểm tra | Backend 1334 test qua (DB `saihanh_public`, số dòng trước/sau không đổi), eval offline 46/46, frontend 420/420, lint, tsc, build sạch | ✅ Chưa xem trên trình duyệt |

---

## Tuần 11 — 21–27/12/2026

**Chủ đề:** Kiểm thử · Dọn code · Merge

| Việc |
|---|
| Kiểm thử end-to-end luồng đặt tour (booking → VNPAY → confirmed → email) |
| Sửa lỗi còn lại, dọn `console.log`, TODO vô chủ, dead code |
| Chạy `dotnet test` và `npm run lint` xanh hoàn toàn |
| Merge tất cả nhánh vào `main` |
| Vẽ sơ đồ kiến trúc (endpoint → service → repository → DB) ✅ Xong 01/12/2026: `docs/architecture/diagrams.md` (3 sơ đồ Mermaid: thành phần, tầng backend, luồng đặt tour + VNPAY) |
| Chuẩn hóa URL trang khách hàng sang tiếng Việt (vd. `/tours` → `/tour`, `/login` → `/dang-nhap`, `/privacy` → `/chinh-sach-rieng-tu`); giữ `/admin/*` tiếng Anh; thêm redirect 301 từ URL cũ trong `next.config.ts` (`redirects()` với `permanent: true` trả 308, cần `statusCode: 301`); cập nhật link nội bộ, email và URL return/IPN VNPAY ✅ Xong 01/12/2026: 13 nhóm URL (giữ `/payment/result` vì đã khai báo với VNPAY); link trong email đơn hàng và email xác thực đổi theo; redirect vĩnh viễn (308) đã chạy thử; bước nhập hành khách vé máy bay là `/ve-may-bay/dat-ve` (`/ve-may-bay/booking` và `/flights/booking` chuyển hướng về đây) |
| Gom `frontend/src/lib/` theo nhóm (`lib/calendar/`, `lib/admin/`, `lib/booking/`, `lib/flights/`, `lib/hotels/`...), sửa import và `tests/*.test.cjs`, không đổi logic ✅ Xong 01/12/2026: 37 file vào `admin/`, `booking/`, `cart/`, `calendar/`, `flights/`, `hotels/`, `tours/` (bỏ tiền tố trùng tên thư mục); kiểu admin tour/lịch khởi hành tách sang `types/admin-catalog.ts` |
| Ghi quy ước CSS vào `docs/design/theme.md`: khi nào dùng Tailwind, khi nào dùng file trong `src/styles/`, tiền tố class theo trang (vd. `adm-`), thứ tự import trong `globals.css`, chỗ đặt CSS cho điện thoại (`mobile.css`) ✅ Xong 01/12/2026: mục "Quy ước CSS" (Tailwind chỉ cho token, chỗ nạp CSS, thứ tự nạp, bảng tiền tố, mốc màn hình) |

---

## Tuần 12 — 28/12/2026–3/1/2027

**Chủ đề:** Báo cáo · Demo

| Việc |
|---|
| Viết báo cáo đồ án (phần tour, VNPAY, kiến trúc) |
| Làm slide thuyết trình |
| Chuẩn bị kịch bản demo — **demo bằng luồng đặt tour trọn vẹn** 📝 Bản nháp 01/12/2026: `docs/demo/kich-ban-demo.md` (chuẩn bị, 9 bước, phần cần mạng, dự phòng); cần chạy thử trên database đủ 001–020 |
| Chạy thử demo trên máy không có mạng (thanh toán mô phỏng) |
| Sửa 4 lỗi từ đợt thử bản demo công khai ✅ Xong 28/12/2026 (mục riêng ở trên); còn build lại và chạy lại bản công khai |

---

## Hoãn lại (chưa xếp tuần)

| Việc | Lý do hoãn |
|---|---|
| Combo trên trang chủ (máy bay + khách sạn, xe + khách sạn) | Chưa có sản phẩm combo: cần bảng mới, API và luồng đặt/thanh toán riêng. Khách sạn và vé chỉ là báo giá chờ xác nhận, nên combo không được ghi "Hot Deal", "giá tốt nhất" hay hứa còn phòng/ghế. Cần thiết kế và duyệt schema trước khi làm |

## Có thì tốt (ngoài đường găng, chờ duyệt)

Các mục dưới đây không làm trước khi luồng tour cốt lõi ổn định. Phạm vi và ước lượng bốn tính năng lớn nằm trong [kế hoạch tính năng tạo dấu ấn](architecture/signature-features.md).

| Việc | Ghi chú |
|---|---|
| Phần B: bản đồ | ✅ Xong: bản đồ văn phòng `/van-phong` và bản đồ lộ trình "Vị trí / Lộ trình" trên trang tour (08/12/2026), MapLibre + OpenFreeMap, không cần khóa |
| Vé khứ hồi | Chờ thiết kế riêng cho báo giá chuyến bay và xác nhận từ đối tác |
| AI tóm tắt đánh giá tour (10.2) | Chỉ khi có đánh giá đủ tin cậy; không thay thế đánh giá gốc |
| So sánh tour | Bổ sung sau luồng tìm kiếm/đặt tour; giới hạn số tour để giao diện dễ đọc |
| Lịch tháng `/lich` | Lịch hiển thị ngày khởi hành; ưu tiên sau tính năng kỳ nghỉ thông minh |
| Theo dõi giá vé | Ngoài phạm vi trước 18/12 (Hướng phát triển). Migration 009 đã có bảng; cần hoàn thiện API, màn hình và job nền trước khi bật |

---

## Quy tắc cắt khi trễ tiến độ

Nếu không đủ thời gian, cắt **từ dưới lên** theo thứ tự sau. **KHÔNG cắt bất kỳ phần nào của tour.**

1. AI tóm tắt đánh giá (10.2) và so sánh tour
2. Phần B: bản đồ và vé khứ hồi
3. Lịch trình AI từ câu tự nhiên — chỉ giữ tìm tour (10.1)
4. Trang `/lich` (lịch tháng hiển thị departure calendar)
5. Theo dõi giá
6. Gợi ý tour/KS/vé không dùng AI (9.3) — thay bằng "tour nổi bật" tĩnh
