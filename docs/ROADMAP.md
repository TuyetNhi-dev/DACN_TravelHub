# Lộ trình phát triển SàiHành (TravelHub)

> Ưu tiên số 1: phân hệ **TOUR** (mô hình Saigontourist) phải chạy hoàn chỉnh trước khi mở rộng sang khách sạn và chuyến bay.
> Phần **vé deal** (commit c84bb70 wip) tạm dừng cho đến Tuần 9.

---

## Trạng thái hiện tại

| Việc | Trạng thái |
|---|---|
| Schema nền + seed tour (20 tour seasonal) | ✅ Xong |
| Giữ chỗ tour 10 phút — atomic UPDATE chống oversell | ✅ Xong |
| TourHoldExpiryJob — trả ghế đúng 1 lần có FOR UPDATE | ✅ Xong |
| Thanh toán mô phỏng — idempotency key, 409 hold_expired | ✅ Xong |
| Countdown frontend, trang chi tiết đơn, hủy đơn | ✅ Xong |
| Auth OTP email, phân quyền 3 vai trò | ✅ Xong |
| VNPAY Part A — VnPayPaymentGateway, chữ ký HMAC-SHA512, 17 tests | ✅ Xong |
| VNPAY Part B — InitiateVnPayAsync, ConfirmVnPayAsync, VnPayConfirmDecision, 10 tests | ✅ Xong |
| Migration 011 — gateway_meta, refund_needed | ✅ Viết file (chưa chạy) |
| Phân trang tour phía backend (offset `page`/`pageSize`) | ✅ Xong |
| Lọc tour phía backend (8.1): API và trang `/tours` (kể cả vùng khởi hành) | ✅ Xong |
| Lịch lọc ngày trên `/tours` (mỗi ngày ghi số tour, theo các bộ lọc khác) | ✅ Xong 24/11/2026 |
| Dọn validateStay | ✅ Xong |

---

## Tuần 6 — 16–22/11/2026

**Chủ đề:** Hoàn thiện trang chi tiết tour · VNPAY hoàn chỉnh · Email xác nhận

| # | Việc | File chính | Trạng thái |
|---|---|---|---|
| 6.1 | Trả ảnh thực từ `tour_images` trong `GET /api/tours/{id}` | `TourRepository`, `TourDtos`, `TourService` | ✅ Đã code (rà lại 24/11/2026) |
| 6.2 | Trả danh sách bao gồm/không bao gồm từ `tour_inclusions` | `TourRepository`, `TourDtos`, `TourService` | ✅ Đã code (rà lại 24/11/2026) |
| 6.3 | Frontend hiển thị ảnh thực + section bao gồm/không bao gồm | `TourDetail.tsx`, `TourInclusions.tsx`, `services/tours.ts`, `types/tour.ts` | ✅ Đã code (rà lại 24/11/2026) |
| 6.4 | VNPAY Part C — endpoint IPN + verify-return + tests | `VnPayEndpoints.cs`, `ServiceRegistration.cs` | ✅ Đã code 30/11/2026 (kèm `POST /api/bookings/{id}/pay/vnpay`); chưa thử với sandbox thật |
| 6.5 | VNPAY Part D — nút VNPAY trong PaymentPanel, trang `/payment/result` | `PaymentPanel.tsx`, `payment/result/page.tsx` | ✅ Đã code 30/11/2026; chưa thử với sandbox thật |
| 6.6 | Email xác nhận sau khi tạo đơn tour (hold) | `BookingService.cs`, `BookingEmail.cs`, `BookingEmailNotifier.cs` | ✅ Đã code 30/11/2026; chưa gửi thử qua SMTP thật |
| 6.7 | Email xác nhận sau khi thanh toán (confirmed) | `BookingPaymentService.cs`, `BookingEmail.cs` | ✅ Đã code 30/11/2026; chưa gửi thử qua SMTP thật |
| 6.8 | Dịch vụ cộng thêm (vé tham quan, thuê xe, visa, tour đoàn): menu, trang `/dich-vu/<slug>`, form yêu cầu tư vấn không cần đăng nhập, quản trị `/admin/service-requests`. Migration 012 (viết file, chưa chạy) | `Features/ServiceRequests/`, `012_service_requests.sql`, `components/services/` | 🔄 A (backend) xong; B–D đang làm |

---

## Tuần 7 — 23–29/11/2026

**Chủ đề:** Nghiệp vụ nâng cao cho tour

| # | Việc | File chính | Trạng thái |
|---|---|---|---|
| 7.1 | Giá em bé (infant): thêm `baby_price` vào `tour_departures`, DTO, pricing | migration, `TourDtos`, `BookingPricing`, `TourBookingPanel.tsx` | ✅ Đã code 30/11/2026 (migration 018 `infant_price`, chưa chạy): em bé dưới 2 tuổi, không chiếm chỗ, tối đa 1/người lớn, bắt buộc ngày sinh; lịch không có giá em bé thì không nhận em bé |
| 7.1b | **Nhớ khi làm 7.1:** giỏ hàng cũng phải có em bé. Migration mới thêm `infant_count` (và `infant_price_seen`) vào `cart_items` (bảng tạo ở migration 013); cập nhật CHECK tổng khách; `CartChoice`/`CartItemDto`/`GuestCartItem`, `CartRules.Status` (so giá em bé) và `Subtotal`; frontend `types/cart.ts`, `cart-rules.ts` (kiểm tra dòng localStorage, link "Đặt ngay" thêm `infants=`), `TourChoiceFields`, `CartItemCard`; dòng giỏ cũ trong localStorage không có trường này → coi là 0 | migration mới, `Features/Cart/*`, `components/cart/*`, `lib/cart-rules.ts` | ✅ Đã code 30/11/2026 cùng migration 018; dòng giỏ cũ trong localStorage đọc là 0 em bé |
| 7.2 | Chính sách hủy tính phí thật — sửa R1: logic `CloseAsync` tính refund theo ngày (thay hardcoded text) | `BookingLifecycle.cs`, `TourDetail.tsx` | ✅ Đã code 30/11/2026 (migration 019, chưa chạy): khách tự hủy tour đã thanh toán đến hết ngày trước ngày đi, phí theo `Booking:CancellationTiers` (mặc định Mẫu A), ghi `refunds`; lịch/giá phòng "giá ưu đãi" không hoàn tiền. Nút "Đã hoàn" (bắt buộc mã giao dịch hoàn VNPAY) và "Hoàn thất bại" (bắt buộc lý do) trong trang đơn admin, dành cho quản lý chi nhánh và admin, có ghi nhật ký: đã code 01/12/2026 |
| 7.3 | Thông tin liên hệ khi đặt hộ — form nhập tên/SĐT/email riêng thay vì đọc từ session | `TourBookingPanel.tsx`, `BookingDtos`, validator | ✅ Đã code 30/11/2026 (migration 020, chưa chạy): tour, khách sạn, vé; tên + SĐT bắt buộc, email tùy chọn; email gửi cả người đặt và người liên hệ |
| 7.4 | Lịch chọn ngày khởi hành: hiển thị ngày lễ VN (âm/dương) | `DepartureTable.tsx`, `tour-display.ts` | ✅ Xong 01/12/2026: bộ lọc ngày ở `/tours` đã dùng `MonthCalendar` (âm lịch + ngày lễ); bảng lịch khởi hành ghi "Dịp …" và thêm ngày âm cho ngày đi, ngày về. Không làm `DepartureCalendar` riêng |
| 7.5 | Quên mật khẩu — OTP email đặt lại mật khẩu. **Đã code (21/11/2026), chờ chạy migration 014:** `/quen-mat-khau`, mã OTP theo mục đích `reset_password` (10 phút, sai 5 lần hủy, 60 giây/lần, tối đa 5 mã/giờ), cùng một thông báo dù email có tồn tại hay không, đổi mật khẩu xong đăng xuất các phiên cũ; kèm lưu `terms_accepted_at` và màn hình "Hoàn tất đăng ký" | `AuthEndpoints.cs`, `PasswordResetService.cs`, `TermsAcceptedAuthorization.cs`, frontend | ✅ Đã code; chưa xác nhận đã chạy migration 014 |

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
| 9.3 | Gợi ý tour/KS/vé kèm câu giải thích (không dùng AI — dựa trên tag, điểm đến, mùa) | `SuggestionService.cs`, `RecommendedSection.tsx` | ⬜ |

---

## Tuần 10 — 14–20/12/2026

**Chủ đề:** AI · Infrastructure

| # | Việc | Ghi chú |
|---|---|---|
| 10.1 | Chatbot AI: tìm tour bằng câu tự nhiên, tư vấn chính sách, lên lịch trình từ dữ liệu thật | Chờ duyệt phạm vi và chọn nhà cung cấp; gọi API nội bộ qua interface provider. Xem [kế hoạch tính năng tạo dấu ấn](architecture/signature-features.md) |
| 10.2 | **Có thì tốt:** AI tóm tắt đánh giá tour (nếu có rating) | Chỉ làm sau chatbot bản đầu và khi có rating đủ tin cậy; xem [kế hoạch tính năng tạo dấu ấn](architecture/signature-features.md) |
| 10.3 | docker-compose: MySQL 8 local thay cho Aiven | `docker-compose.yml`, `.env.example` — ✅ Đã code 01/12/2026: MySQL 8.4 trên `127.0.0.1:3307`, TLS bằng CA riêng của máy (`database/local/make-certs.sh`) để backend giữ `VerifyFull`; lần đầu tự chạy mọi migration + seed (`database/local/init-db.sh`). Hướng dẫn: `docs/setup/database.md` |
| 10.4 | **Chuyển DB khỏi Aiven free tier trước 21/12** | Export → import MySQL local/cloud khác |
| 10.5 | **Deploy: cấu hình lại `KnownProxies`** — backend chỉ tin `X-Forwarded-For` từ loopback (Next.js cùng máy). Nếu proxy/Next.js/load balancer nằm ở máy khác, thêm IP của nó vào `ForwardedHeadersOptions.KnownProxies`; nếu không, rate limit theo IP sẽ gộp mọi khách thành một IP | `SecurityRegistration.cs` (`ConfigureForwardedHeaders`) |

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

---

## Hoãn lại (chưa xếp tuần)

| Việc | Lý do hoãn |
|---|---|
| Combo trên trang chủ (máy bay + khách sạn, xe + khách sạn) | Chưa có sản phẩm combo: cần bảng mới, API và luồng đặt/thanh toán riêng. Khách sạn và vé chỉ là báo giá chờ xác nhận, nên combo không được ghi "Hot Deal", "giá tốt nhất" hay hứa còn phòng/ghế. Cần thiết kế và duyệt schema trước khi làm |

## Có thì tốt (ngoài đường găng, chờ duyệt)

Các mục dưới đây không làm trước khi luồng tour cốt lõi ổn định. Phạm vi và ước lượng bốn tính năng lớn nằm trong [kế hoạch tính năng tạo dấu ấn](architecture/signature-features.md).

| Việc | Ghi chú |
|---|---|
| Phần B: bản đồ | Để ngoài đường găng; chỉ lên lịch khi có thời gian và nguồn bản đồ phù hợp |
| Vé khứ hồi | Chờ thiết kế riêng cho báo giá chuyến bay và xác nhận từ đối tác |
| AI tóm tắt đánh giá tour (10.2) | Chỉ khi có đánh giá đủ tin cậy; không thay thế đánh giá gốc |
| So sánh tour | Bổ sung sau luồng tìm kiếm/đặt tour; giới hạn số tour để giao diện dễ đọc |
| Lịch tháng `/lich` | Lịch hiển thị ngày khởi hành; ưu tiên sau tính năng kỳ nghỉ thông minh |
| Theo dõi giá vé | Migration 009 đã có bảng; cần hoàn thiện API, màn hình và job nền trước khi bật |
| Gợi ý tour/khách sạn/vé không dùng AI (9.3) | Có thể thay bằng danh sách tour nổi bật tĩnh; khách sạn/vé vẫn là báo giá chờ xác nhận |

---

## Quy tắc cắt khi trễ tiến độ

Nếu không đủ thời gian, cắt **từ dưới lên** theo thứ tự sau. **KHÔNG cắt bất kỳ phần nào của tour.**

1. AI tóm tắt đánh giá (10.2) và so sánh tour
2. Phần B: bản đồ và vé khứ hồi
3. Lịch trình AI từ câu tự nhiên — chỉ giữ tìm tour (10.1)
4. Trang `/lich` (lịch tháng hiển thị departure calendar)
5. Theo dõi giá
6. Gợi ý tour/KS/vé không dùng AI (9.3) — thay bằng "tour nổi bật" tĩnh
