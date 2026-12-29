# Danh sách API

Mọi đường dẫn bắt đầu bằng `/api`. Trình duyệt gọi qua proxy cùng origin của Next.js.
Danh sách được lấy từ các `*Endpoints.cs` trong `backend/src/TravelHub.Api/Features/`; khi thêm endpoint hãy
cập nhật bảng này.

Quy ước chung:

- Mọi `POST`/`DELETE` có cookie phiên cần header `X-CSRF-Token` (lấy từ `GET /api/auth/csrf`).
- Lỗi trả định dạng JSON chung, xem [overview.md](overview.md).
- Quyền: **Khách** = không cần đăng nhập; **CUSTOMER** = đã đăng nhập và đã đồng ý điều khoản;
  **STAFF/ADMIN** = nhân viên vận hành.

## Danh mục (công khai)

| Phương thức | Đường dẫn | Ghi chú |
|---|---|---|
| GET | `/api/health/database` | Kiểm tra kết nối; tên database chỉ trả khi chạy Development |
| GET | `/api/tours` | Không tham số: toàn bộ tour đang bán (như trước). Lọc (tùy chọn): `q` (tên, mã, điểm đến; không phân biệt hoa thường, không dấu, kể cả đ/d, bỏ qua khoảng trắng: "Sapa" tìm ra "Sa Pa"; tối đa 100 ký tự), `destinationId`, `minDays`/`maxDays` (1–60), `dateFrom`/`dateTo` (có lịch còn đặt được trong khoảng), `maxPrice` (giá từ), `sort` (`price_asc`, `price_desc`; mặc định theo id), `region` (`NORTH`/`CENTRAL`/`SOUTH`, chỉ xếp tour của khu vực lên đầu, không lọc bỏ; `sort` theo giá được ưu tiên hơn), `departureRegion` (`hcm`/`north`/`central`/`highlands`/`southeast`/`southwest`: bộ lọc "Khởi hành từ", giữ tour có lịch khởi hành từ một thành phố của vùng; nhóm thành phố giống `frontend/src/lib/tours/departure-region.ts`, xem `DepartureRegions.cs`). Phân trang offset `page`, `pageSize` (1–200); có phân trang thì `total` là số tour khớp bộ lọc. Sai tham số: 400 kèm lỗi theo trường |
| GET | `/api/tours/destinations` | Điểm đến có tour đang bán: `id`, `name`, `tourCount`, xếp theo tên |
| GET | `/api/tours/departure-days` | Lịch lọc ngày của `/tour`: `month` (`yyyy-MM`, bắt buộc, từ tháng trước tới 24 tháng tới; sai: 400) cùng mọi bộ lọc của `GET /api/tours` trừ `dateFrom`/`dateTo`, `sort`, `page`. Trả `{ data: [{ date, tourCount }] }`: số tour có lịch còn đặt được mỗi ngày, bằng đúng tổng danh sách sẽ hiện khi chọn ngày đó |
| GET | `/api/tours/suggest` | Gợi ý khi gõ (8.2): `q` (không dấu, đ = d, bỏ qua khoảng trắng; dưới 2 ký tự trả rỗng, không lỗi; quá 100 ký tự: 400). Trả `{ data: { destinations: [{ id, name, tourCount }], tours: [{ id, code, title, destination, basePrice }] } }`, tối đa 5 điểm đến và 6 tour, cái bắt đầu bằng từ khóa xếp trước |
| GET | `/api/tours/{id}` | Chi tiết, lịch khởi hành, ảnh, bao gồm/không bao gồm. Có `holdMinutes` (số phút giữ chỗ, theo `Booking:TourHoldMinutes`), `destinationPoint` và ở mỗi lịch `departurePoint` (`name`, `latitude`, `longitude`; `null` khi chưa có tọa độ) cho bản đồ lộ trình, `minGuests` (số khách tối thiểu để khởi hành; trang tour ghi "Cần tối thiểu N khách để khởi hành" khi lịch `open` và N > 1, "Đảm bảo khởi hành – chuyến chắc chắn đi" khi `guaranteed`) và `lastBookingDate` (ngày cuối nhận khách = ngày đi − `sales_close_days` − 1; `null` khi lịch không còn bán; trang tour ghi "Nhận khách đến hết ngày dd/MM/yyyy"). Lịch bán được khi trạng thái `open` hoặc `guaranteed` và `departure_date − hôm nay > sales_close_days` (migration 026) |
| GET | `/api/tours/{id}/weather` | Thời tiết điểm đến cho một lịch: `from` (bắt buộc), `to` (`yyyy-MM-dd`, tối đa 31 ngày; sai: 400; tour không bán: 404). Trong 16 ngày tới: `mode: "daily"`, từng ngày (nhiệt độ cao/thấp, khả năng mưa, icon); xa hơn: `mode: "monthly"`, trung bình tháng của 3 năm gần nhất, chỉ để tham khảo. Trả **204** khi không có gì để hiện (điểm đến chưa có tọa độ, ngày đã qua, Open-Meteo lỗi hoặc quá 4 giây): trang ẩn khung. Dữ liệu Open-Meteo (CC BY 4.0, không cần khóa), cache 3 giờ (dự báo) và 24 giờ (trung bình tháng) |
| GET | `/api/tours/budget` | Gợi ý tour theo tổng ngân sách: `budget` (VND, 500.000–500.000.000, nhận cả "10.000.000"), `adults` (≥ 1, mặc định 1), `children`, `infants` (≤ số người lớn), người lớn + trẻ em ≤ 20, `departure` (mã vùng như `departureRegion` của `/api/tours`), `month` (`YYYY-MM`, từ tháng này đến 24 tháng tới), `q` (điểm đến hoặc tên tour, khớp như `q` của `/api/tours`, tối đa 100 ký tự). Chỉ xét lịch đang mở, sau hôm nay, còn đủ chỗ (em bé không chiếm chỗ; có em bé thì lịch phải có giá em bé). Tổng tính bằng `BookingPricing.ForTour` như khi đặt, không trừ mã giảm giá. Trả `{ data: { budget, party, fits, stretch } }`, mỗi mục `{ tour, departureId, departureDate, total, difference, reason }` (`difference` = ngân sách − tổng, âm khi vượt; ngày trong `reason` là dd/MM, thêm năm nếu khác năm nay; `tour.upcomingDepartureDates` chỉ còn ngày được chọn). `fits`: tổng ≤ ngân sách, tối đa 8 tour, xếp theo dùng gần hết ngân sách, nhiều ngày hơn, khởi hành sớm hơn; `stretch`: vượt ≤ 10%, tối đa 3, vượt ít trước. Mỗi tour một lịch. Đầu vào sai: 400, lỗi tiếng Việt theo trường |
| GET | `/api/tours/{id}/suggestions` | Gợi ý theo luật, không AI (9.3, xem [suggestions-9.3.md](suggestions-9.3.md)). Trả `{ data: { tours: [{ tour, reasons }], hotels: [{ hotel, reasons }], flights: [{ offer, reasons }] } }`: tối đa 4 tour tương tự, 3 khách sạn ở thành phố khởi hành đêm trước ngày đi, 3 vé bay tới thành phố khởi hành; `reasons` là câu tiếng Việt. Nhóm nào không có thì là mảng rỗng. Id sai: 400; tour không có hoặc không mở bán: 404 |
| GET | `/api/tours/departures/upcoming` | `days` (mặc định 14, 1–30), `limit` (mặc định 8, 1–20). Lịch còn đặt được (open, sau hôm nay, còn chỗ), sớm nhất trước; có `availableSeats`, `adultPrice`, `daysUntilDeparture` tính theo giờ Việt Nam |
| GET | `/api/tour-collections`, `/api/tour-collections/{slug}` | Bộ sưu tập tour theo mùa/chủ đề |
| GET | `/api/hotels` | Giá hợp đồng, chờ xác nhận chỗ. Không tham số: mọi khách sạn đang hợp tác, giá tham khảo theo hôm nay (như trước). Lọc (tùy chọn, 9.2): `q` (tên, thành phố, địa chỉ; không dấu, đ = d; tối đa 100 ký tự), `checkIn` + `checkOut` (đi cùng nhau; từ hôm nay, 1–30 đêm), `rooms` (1–10, mặc định 1), `guests` (≥ số phòng, tối đa 40, mặc định 1 khách/phòng), `maxPrice`, `stars` (1–5), `sort` (`price_asc`, `price_desc`, `stars`; mặc định theo id). Có ngày ở: `referencePricePerNight` là giá rẻ nhất của báo giá phủ từ ngày nhận tới đêm cuối trên loại phòng chứa đủ khách (`max_guests × rooms ≥ guests`, cùng quy tắc khi đặt), khách sạn không có giá như vậy bị ẩn. Phân trang `page`, `pageSize` (1–100); `total` là số khách sạn khớp bộ lọc. Sai tham số: 400 |
| GET | `/api/hotels/{id}` | Chi tiết và loại phòng. Tùy chọn `checkIn` + `checkOut`, `guests`, `rooms` (cùng giới hạn với `GET /api/hotels`): giá mỗi loại phòng là báo giá rẻ nhất phủ từ ngày nhận tới đêm cuối (không có thì `null`), giá "từ" của khách sạn tính như danh sách. Không có ngày ở: giá theo hôm nay. Sai tham số: 400 |
| GET | `/api/flights` | `from`, `to`, `date`, `cabin` |
| GET | `/api/flights/sandbox/search` | Duffel test mode only: `from`, `to`, `date`, optional `returnDate`, `cabin`, `passengers`; never creates bookings |
| GET | `/api/flights/price-calendar` | `from`, `to`, `month`, `cabin` |
| GET | `/api/flights/flexible` | `from`, `to`, `date`, `returnDate` |
| GET | `/api/flights/deals` | Vé deal có quỹ ghế |
| GET | `/api/branches` | Văn phòng, tọa độ, giờ mở cửa |

## Xác thực và tài khoản

| Phương thức | Đường dẫn | Ghi chú |
|---|---|---|
| GET | `/api/auth/csrf` | Lấy CSRF token |
| POST | `/api/auth/register` | Cần `acceptTerms: true`; gửi mã OTP qua email |
| POST | `/api/auth/verify-email` | `{ email, code }`; đúng thì đăng nhập luôn |
| POST | `/api/auth/resend-verification` | Luôn trả cùng thông báo (không lộ email đã đăng ký) |
| POST | `/api/auth/login` | 403 `email_not_verified` khi đúng mật khẩu nhưng chưa nhập mã |
| POST | `/api/auth/password-reset/request`, `/confirm` | Quên mật khẩu bằng OTP |
| GET | `/api/auth/google/config` | `{ clientId }` hoặc `null` |
| POST | `/api/auth/google` | `{ credential }` (Google ID token) |
| POST | `/api/auth/accept-terms` | Màn hình "Hoàn tất đăng ký" |
| GET | `/api/auth/me` | Phiên hiện tại |
| POST | `/api/auth/logout` | Thu hồi phiên |
| POST | `/api/account/phone` | Lưu số điện thoại liên hệ (số Việt Nam) |

## Đặt chỗ, giỏ hàng (CUSTOMER)

| Phương thức | Đường dẫn | Ghi chú |
|---|---|---|
| POST | `/api/bookings/tours` | Giữ chỗ; hết chỗ trả 409; lịch của tour đã ẩn (không `published`) trả 404 như lịch không tồn tại, báo giá cũng vậy. Mỗi khách trong `passengers` có thể kèm `note` (ghi chú đặc biệt: ăn chay, dị ứng, sức khỏe; tùy chọn, tối đa 200 ký tự, server gộp thành một dòng, rỗng thì lưu NULL; quá dài 400 `passengers[i].note`). Ghi chú là dữ liệu nhạy cảm: chỉ trả về ở đơn của khách (`GET /api/bookings/{id}`), đơn trong admin và danh sách đoàn (kể cả cột "Ghi chú" của file Excel); không vào email, thống kê hay trợ lý. Tài khoản chưa có số điện thoại vẫn đặt được nếu gửi kèm `contact` (liên hệ riêng của đơn, trang `/dat-tour`); không có cả hai thì 400 `phone_required`. **Đặt cọc** (migration 032): `paymentPlan` = `"full"` (mặc định) hoặc `"deposit"`; cọc chỉ nhận đơn tour còn ≥ `Booking:Deposit:MinDaysBeforeDeparture` ngày (mặc định 15) và không phải lịch giá ưu đãi, sai thì 400 `paymentPlan`. Tiền cọc = 50% tổng sau khuyến mãi, làm tròn lên 1.000 đ |
| POST | `/api/bookings/tours/quote` | Bước "Xác nhận" của `/dat-tour`: tính giá đúng như lúc tạo đơn (cùng `BookingPricing.ForTour` và kiểm tra mã giảm giá), **không ghi DB, không giữ chỗ, không dùng lượt mã**. Body `{ departureId, adultCount, childCount, infantCount, promotionCode }`; trả `{ priceLines, subtotal, discount, total, seatsLeft, deposit, depositRefusal }`; `deposit` = `{ amount, balance, balanceDueDate }` khi được đặt cọc, `null` kèm lý do ở `depositRefusal` khi không. Cần đăng nhập, rate limit như tạo đơn; lịch đóng hoặc không đủ chỗ: 409 |
| POST | `/api/bookings/hotels`, `/api/bookings/flights` | Báo giá, đơn chờ đối tác (vé deal thì giữ ghế) |
| GET | `/api/bookings/me`, `/api/bookings/{id}` | Đơn của chính khách. Đơn tour có `program` (`itinerary`, `included`, `excluded`, `isCurrent`): chương trình lưu lúc đặt; đơn đặt trước 26/12/2026 trả chương trình hiện hành với `isCurrent: true`. Vé (`/ticket`) cũng có `program`. Chi tiết có `tourId` (đơn tour, cho nút "Đặt lại") và `serverNow` (giờ server UTC: đồng hồ giữ chỗ đếm theo giờ server, không theo giờ máy khách) Đơn tour có thêm `departureStatus` (trạng thái lịch: `open`, `closed`, `guaranteed`, `in_progress`, `completed`, `cancelled`; `null` với khách sạn và vé); trang đơn và "Đơn của tôi" hiện "Đã chốt đoàn", "Đang diễn ra" hoặc "Chuyến đi đã hoàn tất" khi đơn đã xác nhận hoặc hoàn tất |
| POST | `/api/bookings/{id}/pay` | Thanh toán mô phỏng; hết hạn giữ chỗ trả 409; tắt `Booking:SimulatedPaymentEnabled` (mặc định ngoài Development) trả 403 `simulated_payment_disabled`. Đơn có `canPaySimulated` cho biết nút có hiện không. Số tiền là `amountDueNow` của đơn: tiền cọc, toàn bộ, hoặc **phần còn lại** của đơn đã cọc (`canPayBalance`, trước hạn); cổng VNPAY tạo giao dịch mới đúng số đó, IPN kiểm số tiền, mỗi `vnp_TxnRef` chỉ ghi một lần. SePay chỉ cho thanh toán toàn bộ |
| PUT | `/api/bookings/{id}/invoice` | Chủ đơn thêm/sửa thông tin hóa đơn VAT công ty `{ companyName, taxCode, address, email }` (mã số thuế 10 số hoặc 10 số kèm `-XXX`); gửi toàn trống để bỏ. Đã xuất hóa đơn: 409; đơn người khác: 404 |
| GET | `/api/promotions/check` | Đã đăng nhập, giới hạn tần suất như tạo đơn. `code`, `serviceType`, `tourId`, `amount` (tổng tiền trang đang hiện). Trả `{ code, discount, message }`: chỉ để xem trước, không giữ lượt |
| POST | `/api/bookings/{id}/pay/sepay` | Tạo bộ trường checkout SePay sandbox đã ký; khách gửi form để mở QR |
| POST | `/api/bookings/{id}/pay/sepay/verify` | Khách quay về từ SePay: server tự gọi API tra đơn của SePay (`GET /v1/order/detail/{mã đơn}`), có giao dịch đã duyệt thì ghi nhận như IPN; trả đơn hiện tại. SePay lỗi: 502 `sepay_unavailable` |
| POST | `/api/payments/sepay/ipn` | IPN SePay; xác thực `X-Secret-Key`, xác nhận đơn idempotent |
| POST | `/api/bookings/{id}/cancel` | Hủy đơn |
| GET | `/api/bookings/{id}/ticket` | Vé điện tử của đơn tour đã thanh toán (QR không chứa thông tin cá nhân); đơn chưa thanh toán trả 409, đơn của người khác hoặc không phải tour trả 404, chưa cấu hình `Ticket:SigningKey` trả 503 |
| GET | `/api/cart` | Giỏ hàng của tài khoản |
| POST | `/api/cart/items`; DELETE `/api/cart/items/{id}` | Thêm/sửa, xóa dòng |
| POST | `/api/cart/merge` | Gộp giỏ của khách vãng lai khi đăng nhập |
| POST | `/api/cart/quote` | Khách: báo giá giỏ lưu ở trình duyệt |

## Yêu cầu dịch vụ cộng thêm

| Phương thức | Đường dẫn | Quyền |
|---|---|---|
| POST | `/api/service-requests` | Khách; nếu đang đăng nhập thì yêu cầu gắn với tài khoản (`user_id`, migration 035) |
| GET | `/api/admin/service-requests` | STAFF/ADMIN; `q`, `serviceType`, `status`, `page`, `pageSize` |
| GET | `/api/admin/service-requests/new-count` | STAFF/ADMIN; số yêu cầu chưa liên hệ |
| GET | `/api/admin/service-requests/{id}` | STAFF/ADMIN; có `messages` (trao đổi với khách, tách khỏi `notes` nội bộ); mở trang thì tin của khách tính là đã đọc. Danh sách có `unreadCustomerMessages` |
| POST | `/api/admin/service-requests/{id}/status`, `/notes`, `/assign-to-me`, `/unassign` | STAFF/ADMIN |
| POST | `/api/admin/service-requests/{id}/replies` | STAFF/ADMIN; `{ message }` 1–2.000 ký tự. Lưu tin, ghi audit `service_request.reply`, yêu cầu `new` sang `contacted`, rồi gửi email (tiêu đề có mã yêu cầu). Email lỗi: tin vẫn lưu, `emailStatus = failed`; không có email: `no_address`. Giới hạn tốc độ theo người dùng |
| POST | `/api/admin/service-requests/{id}/messages/{messageId}/resend` | STAFF/ADMIN; chỉ tin có email lỗi (khác: 404); ghi audit `service_request.reply_resend` |
| GET | `/api/me/service-requests`, `/unread-count`, `/{id}` | Khách đã đăng nhập, chỉ yêu cầu của chính mình (khác: 404); không có ghi chú nội bộ, người phụ trách hay tên nhân viên. Mở chi tiết thì trả lời của nhân viên tính là đã đọc |
| POST | `/api/me/service-requests/{id}/messages` | Khách trả lời `{ message }` 1–2.000 ký tự; giới hạn tốc độ theo người dùng. Khách gửi lúc chưa đăng nhập chỉ nhận email và trả lời qua hotline |

## Quản trị đơn (STAFF/ADMIN)

| Phương thức | Đường dẫn | Ghi chú |
|---|---|---|
| GET | `/api/admin/bookings` | `status`, `serviceType`; `balance` = `due_soon` (đơn cọc còn nợ, hạn trong 3 ngày) hoặc `overdue` (quá hạn, chờ tác vụ nền hủy). Mỗi đơn có `payment` = `{ plan, depositAmount, amountPaid, balanceDue, balanceDueAt, orderValue }`; chi tiết đơn có thêm `payments` (lịch sử từng lần thanh toán) |
| GET | `/api/admin/bookings/{id}` | |
| POST | `/api/admin/bookings/{id}/confirm`, `/reject`, `/complete` | Xác nhận cần mã xác nhận của đối tác; đơn khách sạn/vé thường sang `awaiting_payment` với hạn thanh toán `paymentDueAt` = lúc xác nhận + `Booking:PartnerPaymentHours` (mặc định 24 giờ, migration 027) và email "Đối tác đã xác nhận – mời thanh toán trước …". Quá hạn: tác vụ nền hủy đơn đúng một lần và gửi email; thanh toán mô phỏng sau hạn trả 409 `payment_overdue`; tiền VNPAY tới sau khi đơn đã hủy thành `refund_needed` như cũ. `/reject` nhận `{ reason }` 5–500 ký tự (bắt buộc), ghi audit và gửi email "Đối tác từ chối" (đơn giữ chỗ: email báo hủy kèm lý do) |
| POST | `/api/admin/bookings/{id}/refunds/{refundId}/resolve` | Đóng khoản hoàn đang chờ của VNPAY hoặc SePay (BRANCH_MANAGER trong phạm vi quản lý, ADMIN; STAFF nhận 403). Body `{ outcome: "succeeded", providerRefundId }` (mã giao dịch hoàn trên cổng VNPAY, tối đa 160 ký tự, không trùng) hoặc `{ outcome: "failed", reason }` (tối đa 500 ký tự). Trạng thái cuối; đã xử lý hoặc mã trùng: 409. Ghi `audit_logs` (`booking.refund`), trả lại hoạt động của đơn; "đã hoàn" gửi email cho khách |
| POST | `/api/admin/bookings/{id}/refunds/{refundId}/retry` | "Tạo lại khoản hoàn" cho khoản `failed` (BRANCH_MANAGER trong phạm vi quản lý, ADMIN; STAFF 403): khoản `pending` mới cùng số tiền, `retryOfId` trỏ về khoản cũ, ghi audit. Mỗi khoản thất bại chỉ tạo lại một lần (409); tổng tiền hoàn (chờ + đã hoàn) của một thanh toán không vượt số đã thu (409, kiểm trong transaction có khóa dòng thanh toán). Từ 26/12/2026: khoản hoàn cao hơn bảng phí hủy (hoặc nhân viên tự chọn số tiền khi không có bảng phí) thì người đánh dấu "đã hoàn" phải khác người tạo (403, câu UPDATE kiểm lại); khoản hoàn và hàng đợi trả thêm `createdByName`, `resolvedByName`, `retryOfId`, `needsSecondApprover` (hàng đợi thêm `retriedById`, trang đơn thêm `canRetry`) |
| GET, POST | `/api/admin/bookings/{id}/partial-cancel/quote?passengerIds=…`, `/api/admin/bookings/{id}/partial-cancel` | "Hủy bớt khách" của đơn tour đã thanh toán, trước ngày đi (BRANCH_MANAGER chi nhánh bán / ADMIN; STAFF 403; ngoài phạm vi 404). Báo giá: `seats`, `cancelledAmount` (giá các khách bị hủy trừ phần giảm giá phân bổ), `feePercent`, `fee`, `policyRefund` theo bảng phí. POST `{ passengerIds, refundAmount, expectedPolicyRefund, reason }`: phải còn ít nhất 1 người lớn, em bé ≤ người lớn, không hủy hết (dùng `cancel-paid`), không hủy khách đã check-in (409), báo giá đổi thì 409. Một transaction: đánh dấu khách đã hủy, giảm số khách và dòng giá trong snapshot, trả chỗ, khoản hoàn (`policy_amount` = theo bảng phí; nâng lên thì áp quy tắc người thứ hai), tăng `version` vé, `booking_changes`, audit; email sau commit. Chi tiết đơn có `changes` và hành khách có `id` |
| GET, POST | `/api/admin/bookings/{id}/date-change/options`, `/api/admin/bookings/{id}/date-change` | "Đổi ngày khởi hành" của đơn tour đã thanh toán (BRANCH_MANAGER chi nhánh bán / ADMIN; STAFF 403; ngoài phạm vi 404). Danh sách: lịch cùng tour sắp tới với `seatsLeft`, `newPrice` (cùng số khách, cùng tỷ lệ giảm giá), `feePercent`, `fee`, `refund`, `allowed`, `refusal` (giá cao hơn, ngừng nhận khách, không đủ chỗ, không nhận em bé); còn dưới 7 ngày (theo `Booking:DateChangeTiers`) trả 409. POST `{ departureId, expectedRefund, refundAmount?, reason? }`: lịch đắt hơn, khách đã check-in, dưới 7 ngày, báo giá đổi → 409. Khóa hai lịch theo id tăng dần rồi mới khóa đơn (deadlock 1213 → 409); giữ chỗ lịch mới bằng UPDATE có điều kiện (`OnSaleSql`), trả chỗ lịch cũ, compare-and-set `tour_booking_details`, snapshot mới (ngày, dòng giá; giữ chương trình), khoản hoàn chênh lệch, tăng `version` vé, `booking_changes`, audit `booking.date_change`; email sau commit |
| POST | `/api/admin/bookings/{id}/cancel` | Hủy đơn **chưa thanh toán** (mọi nhân viên trong phạm vi); body `{ reason }` 5–500 ký tự (bắt buộc, ghi audit, gửi trong email báo hủy); ghế giữ được trả lại |
| POST | `/api/admin/bookings/{id}/cancel-paid` | Hủy đơn **đã thanh toán** thay khách (BRANCH_MANAGER/ADMIN trong phạm vi; đơn khách sạn/vé cần phạm vi toàn quốc; STAFF 403). Body `{ refundAmount, reason }`: tour hoàn ít nhất theo bảng phí, tối đa 100%; khách sạn/vé 0 tới số đã trả; lý do 5–400 ký tự (nội bộ, không gửi khách). Chưa thanh toán hoặc đã tới ngày dùng dịch vụ: 409. Ghi `refunds` và `audit_logs`, gửi email báo hủy |
| POST | `/api/admin/bookings/{id}/invoice` | Mọi nhân viên trong phạm vi ghi số hóa đơn VAT đã xuất trên phần mềm hóa đơn điện tử bên ngoài: `{ invoiceNumber }` (tối đa 50 ký tự). Chỉ đơn đã thanh toán và có yêu cầu hóa đơn, chưa ghi lần nào (409). Ghi `audit_logs` (`booking.invoice`). Danh sách `GET /api/admin/bookings?invoice=pending` lọc đơn chờ xuất hóa đơn |
| POST | `/api/admin/bookings/{id}/reminder-preview` | "Gửi nhắc thử": chỉ ADMIN (người khác 403). Gửi email nhắc trước khởi hành của đơn tour này tới **email của admin đang đăng nhập** (tiêu đề có "[Thử]"), không gửi khách, không đặt `reminder_sent_at`. Ghi `audit_logs` (`booking.reminder_preview`). Đơn không phải tour 409; gửi email lỗi 503. Trả `{ sentTo }` |
| GET | `/api/admin/stats` | Trang `/admin/thong-ke`, chỉ đọc. BRANCH_MANAGER (phạm vi quản lý) và ADMIN; STAFF nhận 403. Tham số `from`, `to` (ngày Việt Nam, gồm cả hai đầu; mặc định 30 ngày tới hôm nay; tối đa 400 ngày, sai thì 400), `serviceType` (`tour`, `hotel`, `flight`), `scope`. Trả thẻ số (doanh thu thuần, số đơn, đơn đã xác nhận, tỉ lệ hủy, giá trị TB đơn đã thanh toán) kèm kỳ trước cùng độ dài và % thay đổi (`null` khi kỳ trước bằng 0); doanh thu theo ngày (≤62 ngày) hoặc tháng; đơn theo trạng thái; tiền thu theo kênh; 10 tour thu nhiều nhất; lịch 14 ngày tới lấp đầy dưới 30%; tổng hoàn tiền đang chờ. Không trả tên, email hay số điện thoại khách. Cache 60 giây theo phạm vi và bộ lọc; `outstanding` = `{ orders, amount }` "Còn phải thu" của đơn cọc trong phạm vi (tính tới hiện tại, không cộng vào doanh thu) |
| GET | `/api/admin/dashboard` | Dashboard theo phạm vi xem (`scope`). Có `underMinimum`: lịch `open`/`closed` khởi hành từ ngày mai tới 7 ngày tới (giờ VN) mà số khách của đơn **đã xác nhận hoặc hoàn tất** (người lớn + trẻ em) nhỏ hơn `min_guests`; đơn đang giữ chỗ chưa thanh toán không tính. Lọc theo chi nhánh điều hành, tối đa 30 dòng; `todo.departuresBelowMinimum` là số dòng này. `/api/admin/stats` trả cùng danh sách (`underMinimum`) theo phạm vi quản lý. Không tự hủy lịch: xử lý bằng "Chốt đoàn" hoặc "Hủy chuyến" ở trang lịch khởi hành |
| GET | `/api/admin/refunds` | Hàng đợi hoàn tiền theo phạm vi (`scope`, `status`, `page`), khoản chờ hoàn xếp trước; `canResolve` cho biết người xem có đóng được khoản đó không |

**Cách tính thống kê (`/api/admin/stats`).** Đơn và tiền tính theo chi nhánh bán (`bookings.selling_branch_id`), lịch
khởi hành theo chi nhánh điều hành. Doanh thu thuần = tổng `payments` `succeeded` có `paid_at` trong kỳ − tổng
`refunds` `succeeded` có `created_at` trong kỳ, chỉ tính khoản hoàn của thanh toán đã được tính (khoản trả lại cho
thanh toán trùng hay trễ, trạng thái `refund_needed`, không bao giờ là doanh thu). Doanh thu có thể **âm** và được
hiện đúng như vậy. Hạn chế: ngày hoàn là ngày tạo khoản hoàn (`refunds.created_at`), vì bảng chưa có cột ngày hoàn
xong; khoản hoàn VNPAY/SePay được nhân viên xác nhận ở kỳ sau vẫn tính vào kỳ tạo yêu cầu.

**Email nhắc trước khởi hành (migration 025).** Mặc định **tắt** (`Booking:ReminderEnabled` = `false`, xem
[backend.md](../setup/backend.md)); khi tắt, tác vụ không quét DB và không gửi, "Gửi nhắc thử" vẫn dùng được. Khi bật,
tác vụ nền `DepartureReminderJob` chạy lúc khởi động và mỗi
`Booking:ReminderSweepMinutes` phút (mặc định 60): chọn đơn tour `confirmed` của lịch không bị hủy hay đã hoàn thành,
ngày đi từ ngày mai tới hôm nay + `Booking:ReminderDaysBefore` (mặc định 2, giờ VN; nhắc bù nếu máy chủ từng tắt), và
`booking_items.reminder_sent_at` còn trống. Mỗi đơn được "nhận" bằng `UPDATE … SET reminder_sent_at = now WHERE
reminder_sent_at IS NULL` trước khi gửi (đúng một lần kể cả khi hai tiến trình chạy cùng lúc); gửi tới chủ tài khoản
lỗi thì đặt lại NULL để lượt sau gửi lại; email người liên hệ (đặt hộ) lỗi chỉ ghi log. Nội dung: tour, ngày đi, nơi
khởi hành, điểm và giờ tập trung (`tour_departures.meeting_point`, `meeting_time`; thiếu thì "Nhân viên sẽ liên hệ báo
điểm đón"), số khách, hotline, giấy tờ cần mang, link vé điện tử. Không có ghi chú khách. `PUT
/api/admin/departures/{id}`, `POST /api/admin/tours/{id}/departures` và `/departures/bulk` nhận thêm `meetingPoint`
(tối đa 255 ký tự) và `meetingTime` (`HH:mm`); bỏ trống thì không có (khi sửa: xóa). Từ 26/12/2026 cũng nhận
`salesCloseDays` (0–30, bỏ trống là 2). Đổi điểm hoặc giờ tập trung (kể cả xóa) thì sau khi lưu, mỗi đơn đã thanh toán
nhận một email "Thay đổi điểm/giờ tập trung" (gửi ngoài transaction, lỗi gửi chỉ ghi log). Sửa lịch đang `in_progress`, `completed` hoặc `cancelled` trả 409 (câu UPDATE
kiểm lại trạng thái). Lịch trả thêm `paidGuests` (người lớn + trẻ em của đơn đã thanh toán); chuyển sang `guaranteed`
khi `paidGuests < minGuests` phải có `reason` 5–500 ký tự, audit ghi "X/Y khách đã thanh toán".

Hủy lịch khởi hành (`POST /api/admin/departures/{id}/status` với `cancelled`) đóng luôn mọi đơn của lịch trong cùng
transaction: đơn giữ chỗ bị hủy, đơn đã thanh toán bị hủy và hoàn 100% (kể cả lịch giá ưu đãi), mỗi đơn một dòng
audit và một email kèm lý do hủy. Lịch trả thêm `paidBookings`, `paidTotal` để màn hình báo trước số tiền phải hoàn.

Hoàn thành lịch (`status` = `completed`, chỉ từ `in_progress` và từ ngày về) chuyển luôn mọi đơn **đã xác nhận** của
lịch sang `completed` trong cùng transaction, mỗi đơn một dòng audit `booking.complete`; đơn ở trạng thái khác giữ
nguyên, không hoàn tiền, không trả chỗ.

## Khách sạn và vé máy bay deal (phạm vi toàn quốc)

Khách sạn và đơn vé không thuộc chi nhánh nào, nên chỉ nhân viên phạm vi toàn quốc xem (STAFF trở lên) và sửa
(BRANCH_MANAGER/ADMIN); nhân viên chi nhánh/khu vực nhận 403. `GET /api/admin/context` trả `viewNationwide`,
`manageNationwide`. Mọi thao tác ghi đều ghi `audit_logs` (`hotel`, `flight_offer`, không gắn chi nhánh).

| Phương thức | Đường dẫn | Ghi chú |
|---|---|---|
| GET | `/api/admin/hotels` | `q`, `status`, `page` |
| GET | `/api/admin/hotels/{id}` | Kèm loại phòng và các khoảng giá |
| POST, PUT | `/api/admin/hotels`, `/api/admin/hotels/{id}` | Tạo khách sạn tạo luôn đối tác `hotel` cùng tên; "ẩn" là `inactive` |
| POST, PUT | `/api/admin/hotels/{id}/room-types`, `/room-types/{roomTypeId}` | Tên, số khách tối đa (1–20); không có số phòng; trùng tên 409 |
| POST, PUT | `/api/admin/hotels/{id}/room-types/{roomTypeId}/offers`, `/offers/{offerId}` | Giá/đêm > 0, `validFrom ≤ validTo`, `active`/`disabled`. Các khoảng chưa tắt của một loại phòng không được chồng ngày (tính cả hai đầu): 409. Không xóa, chỉ tắt |
| GET | `/api/admin/flight-offers` | Báo giá chuyến chưa khởi hành: `originId`, `destinationId`, `departFrom`, `departTo` (ngày Việt Nam), `cabin`, `kind` (`deal`/`quote`) |
| PUT | `/api/admin/flight-offers/{id}/allotment` | `{ allotmentSeats }` 1–500, `null` để gỡ deal. Không nhỏ hơn số ghế đã bán hoặc đang giữ; chỉ gỡ khi chưa bán ghế nào; chuyến đã bay: 409. Không sửa giá |
| POST | `/api/admin/flight-offers/{id}/featured`, `/status` | Ghim nổi bật; `active`/`disabled` (tắt thì khách không tìm và đặt được nữa) |

Tạo đơn (`POST /api/bookings/tours|hotels|flights`) nhận thêm `invoice` (thông tin hóa đơn VAT công ty, không bắt buộc)
và `promotionCode` (không bắt buộc). Máy chủ khóa dòng mã,
kiểm tra trạng thái, thời hạn, tổng lượt, số lần mỗi khách, dịch vụ/tour áp dụng và đơn tối thiểu, tính số giảm (mã % có
trần) sao cho đơn còn ít nhất 10.000 ₫, rồi ghi `bookings.discount_total` và `promotion_redemptions` trong cùng
transaction. Mã sai trả 400 ở trường `promotionCode`. Đơn chưa thanh toán bị đóng (hết hạn, hủy, đối tác từ chối) trả lại
lượt đúng một lần; đơn đã thanh toán giữ lượt.

## Mã giảm giá (phạm vi toàn quốc)

| Phương thức | Đường dẫn | Ghi chú |
|---|---|---|
| GET | `/api/admin/promotions`, `/api/admin/promotions/{id}` | Nhân viên toàn quốc. `q`, `status`, `page` |
| POST, PUT | `/api/admin/promotions`, `/api/admin/promotions/{id}` | BRANCH_MANAGER/ADMIN toàn quốc. Mã 4–30 chữ in hoa/số (trùng 409); `%` 1–100 có `maxDiscountAmount`, hoặc số tiền; `startDate`–`endDate` theo ngày Việt Nam; `quota` không nhỏ hơn số lượt đã dùng (409); `serviceTypes`, `tourCodes` (mã tour không có: 400). Không xóa, chỉ tạm dừng/kết thúc. Ghi `audit_logs` (`promotion`) |

## Khách hàng

| Phương thức | Đường dẫn | Ghi chú |
|---|---|---|
| GET | `/api/admin/customers` | Mọi nhân viên: khách có ít nhất một đơn do chi nhánh trong phạm vi bán (toàn quốc: mọi khách). `scope`, `q` (tên, email, số điện thoại), `status`, `page` |
| GET | `/api/admin/customers/{id}` | Hồ sơ và các đơn trong phạm vi xem; khách ngoài phạm vi 404 |
| POST | `/api/admin/customers/{id}/lock`, `/unlock` | Chỉ ADMIN. `{ reason }` bắt buộc khi khóa (5–500 ký tự). Khóa không hủy đơn; phiên đăng nhập bị từ chối ở request kế tiếp. Sai trạng thái 409. Audit `user.lock`/`user.unlock` |

## Trợ lý AI

| Phương thức | Đường dẫn | Ghi chú |
|---|---|---|
| POST | `/api/assistant/chat` | `{ message, history }`; khách vãng lai dùng được, cần header CSRF. Trả `{ reply, tours, sources, followUps }`: `tours` là `{ tour, nextDepartureDate, availableSeats }` (`tour` là `TourSummaryDto` từ các công cụ tour, ngày và số chỗ của lịch đặt được gần nhất), `sources` là liên kết trang FAQ/chính sách/cẩm nang/kỳ nghỉ, `followUps` là 2–3 câu hỏi tiếp. Ở Development có thêm header `X-Assistant-Tools` (tên công cụ đã gọi, cho bộ đánh giá). Câu hỏi rỗng hoặc quá 500 ký tự trả 400, quá 6 câu/phút trả 429, chưa có khóa Gemini/Gemini lỗi/quá 15 giây trả 503 (`code: assistant_unavailable`). Xem [cài đặt](../setup/ai-assistant.md). |

## Check-in đoàn (migration 017)

Mọi nhân viên có phạm vi xem chi nhánh điều hành lịch được check-in; chỉ BRANCH_MANAGER/ADMIN của chi nhánh đó được hoàn tác. Check-in mở từ 1 ngày trước ngày đi tới ngày về, lịch không bị hủy hay đã kết thúc (ngoài khoảng đó trả 409). Mọi thao tác ghi đều ghi `audit_logs` trong cùng transaction, không ghi tên khách hay mã vé.

| Phương thức | Đường dẫn | Ghi chú |
|---|---|---|
| GET | `/api/admin/departures/{id}/check-in` | Đơn đã thanh toán của lịch, từng hành khách và trạng thái check-in |

### Dự báo số khách

| Phương thức | Đường dẫn | Ghi chú |
|---|---|---|
| GET | `/api/admin/departures` | Thêm `atRisk=true`: chỉ lịch có dự báo mới nhất ở mức rủi ro cao hoặc trung bình. Mỗi lịch có thêm trường `forecast` (`{ method, predicted, low, high, risk, riskProbability, paidNow, daysBefore, basis, trainedOnSimulated, computedAt }`, hoặc `null` khi chưa tính); `predicted` là `null` khi chưa đủ dữ liệu |
| GET | `/api/admin/departures/{id}/forecast` | Nhân viên trở lên, trong phạm vi xem (ngoài phạm vi 404). `{ departureId, tourCode, tourTitle, departureDate, capacity, minGuests, actual: [{ daysBefore, cumulativePaid }], forecast }` cho biểu đồ đường cong đặt chỗ |
| POST | `/api/admin/forecasts/recompute` | Chỉ ADMIN (vai trò khác 403), cần header CSRF. "Tính lại": chạy ngay như tác vụ nền mỗi đêm, trả `{ computed, computedAt, method }`, ghi audit `forecast.recompute`. Chỉ ghi bảng `departure_forecasts` |
| — | (check-in) | Từ 26/12/2026 chỉ mở khi lịch ở `guaranteed`, `closed` hoặc `in_progress` (lịch `open` trả 409 "chưa Đảm bảo khởi hành hoặc Chốt danh sách"); câu SQL khóa hành khách kiểm lại trạng thái lịch |
| POST | `/api/admin/departures/{id}/check-in/scan` | `{ payload }` từ mã QR; kiểm tra chữ ký, version, lịch, đơn đã thanh toán; chỉ đọc, trả đơn của vé. Chữ ký sai 400, vé không có 404, sai lịch/đã cấp lại/chưa thanh toán 409 |
| POST | `/api/admin/departures/{id}/check-ins` | `{ passengerIds }`; khách đã check-in trả 409 và không ghi gì |
| DELETE | `/api/admin/departures/{id}/check-ins/{passengerId}` | Hoàn tác (quản lý); khách chưa check-in trả 404 |

### Trợ lý vận hành

| Phương thức | Đường dẫn | Ghi chú |
|---|---|---|
| POST | `/api/admin/assistant/chat` | Nhân viên trở lên, cần header CSRF. `{ message, history }` như trợ lý khách. Trả `{ reply, cards, usedAi }`; `cards` là `{ kind, title, url }` dẫn tới trang quản trị. Chỉ đọc: phạm vi lấy từ phiên, công cụ lọc theo vai trò. Không có Gemini hoặc Gemini lỗi vẫn trả 200 với `usedAi: false` (tổng hợp theo quy tắc). Câu hỏi rỗng/quá 500 ký tự 400, chưa đăng nhập 401, khách hàng 403, quá `Ai:AdminChatsPerMinute` 429. Xem [admin-assistant.md](admin-assistant.md) |
| GET | `/api/admin/assistant/briefing` | Nhân viên trở lên. "Bản tin hôm nay": `{ summary, tasks, usedAi }`, `tasks` là `{ priority (high/medium/low), title, reason, card }` do quy tắc xếp hạng theo phạm vi của phiên; model (nếu có) chỉ viết `summary`. Không có Gemini vẫn 200. Chưa đăng nhập 401, khách hàng 403, quá giới hạn 429 |
| GET | `/api/admin/assistant/review?days=` | Chỉ ADMIN (vai trò khác 403). "Rà soát": `{ from, to, summary, findings, usedAi }`, `findings` là `{ severity, kind, title, explanation, evidence: [{ at, actor, text }], card }` tìm theo quy tắc trong `days` ngày gần nhất (1–90, mặc định 30). Không có Gemini vẫn 200 |
| POST | `/api/admin/assistant/drafts/service-requests/{id}` | Nhân viên trở lên, cần header CSRF. Bản nháp trả lời yêu cầu dịch vụ `{ draft, usedAi }`; không gửi gì cho khách. Yêu cầu không có 404 |
| POST | `/api/admin/assistant/drafts/bookings/{id}` | Nhân viên trở lên, cần header CSRF. Bản tóm tắt đơn `{ draft, usedAi }`. Đơn ngoài phạm vi xem 404 |
