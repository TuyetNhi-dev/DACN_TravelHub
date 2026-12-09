# Rà soát bảo mật (08/12/2026)

ROADMAP việc 7. Phạm vi: toàn bộ backend (ASP.NET Core) và frontend (Next.js), ưu tiên thanh toán VNPAY/SePay,
giữ chỗ, phân quyền admin, đăng nhập/OTP, trợ lý Hành và các endpoint mới (thời tiết, bản đồ).
Cách làm: lập mô hình mối đe dọa theo STRIDE cho từng ranh giới tin cậy, đọc code, chạy `npm audit` và
`dotnet list package --vulnerable`, dò bí mật trong lịch sử git.

## Đã đạt

| Phần | Kiểm soát |
|---|---|
| Phân quyền admin | Test liệt kê mọi route `/api/admin` thật sự được map và kiểm tra từng vai trò bị từ chối trước khi đọc dữ liệu; route mới thiếu case test thì test hỏng |
| Thanh toán | Chữ ký VNPAY (HMAC-SHA512) và secret IPN SePay so sánh thời gian hằng, kiểm tra trước khi đọc tham số; số tiền so với `bookings.total` của server; khóa `FOR UPDATE`; mỗi giao dịch xử lý một lần |
| Giữ chỗ | Trừ chỗ bằng một câu `UPDATE` có điều kiện (không bán vượt); trả chỗ khi hết hạn kiểm tra lại dưới khóa, đúng một lần |
| Đăng nhập | Cookie `HttpOnly` + `SameSite=Strict` + `Secure` (ngoài môi trường dev), CSRF cho mọi request ghi, mật khẩu băm PBKDF2, chống dò email (hash giả, một thông báo lỗi), OTP sai 5 lần thì hủy mã |
| Đơn hàng | Đơn, vé, hủy, hóa đơn đều lọc theo `customerId` (không xem được đơn người khác) |
| Trợ lý Hành | Câu trả lời của model hiển thị dạng văn bản (React escape); tool chỉ đọc dữ liệu công khai, kiểm tra mọi tham số; có rate limit và CSRF |
| Dữ liệu | SQL tham số hóa; không có bí mật trong lịch sử git; `.env` và chứng chỉ không được theo dõi |
| Thư viện | Backend 0 gói có lỗ hổng; frontend 0 lỗ hổng (sau khi sửa lỗi 5) |

## Lỗi tìm thấy

| # | Mức | Lỗi | Trạng thái |
|---|---|---|---|
| 1 | Trung bình | Khách trả lần hai cho đơn đã thanh toán (2 tab): khoản thứ hai không được ghi, không vào hàng chờ hoàn tiền; SePay nhận 400 nên gửi lại liên tục | Đã sửa: kết quả `DuplicatePayment` ghi khoản tiền `refund_needed` và tạo dòng hoàn tiền cho cả VNPAY và SePay |
| 2 | Trung bình | Không có security header: trang thanh toán và admin bị nhúng iframe được (clickjacking) | Đã sửa: `frame-ancestors 'none'`, `X-Frame-Options`, `nosniff`, `Referrer-Policy`, `Permissions-Policy` ở cả Next.js và API |
| 3 | Thấp | Đăng nhập chỉ giới hạn theo IP, chưa khóa theo tài khoản | **Hạn chế đã biết** (xem dưới) |
| 4 | Thấp | `/api/health/database` công khai trả tên database | Đã sửa: tên chỉ trả khi chạy Development |
| 5 | Thấp | Lỗ hổng trong thư viện lập trình (`cross-spawn`, `minimatch`) | Đã sửa bằng `npm audit fix` (bản vá, không `--force`) |

## Hạn chế đã biết

**Giới hạn đăng nhập theo tài khoản (lỗi 3).** Hiện chỉ có giới hạn 20 yêu cầu/phút mỗi IP. Kẻ tấn công dùng nhiều IP
có thể thử mật khẩu một tài khoản nhiều lần. Rủi ro được giảm nhờ: mật khẩu băm PBKDF2 làm chậm mỗi lần thử, cùng một
thông báo lỗi cho mọi trường hợp, OTP có giới hạn riêng. Không sửa trước hạn chốt 20/12 vì là thay đổi logic đăng nhập.
Hướng sửa: đếm số lần sai theo email (ví dụ khóa tạm sau 10 lần trong 15 phút), lưu ở bộ nhớ dùng chung (Redis) khi
chạy nhiều máy chủ, vì bộ đếm trong bộ nhớ của từng tiến trình sẽ không chính xác.

**Chưa bật CSP đầy đủ.** Chỉ có `frame-ancestors 'none'`. CSP đầy đủ cần cho phép bản đồ OpenFreeMap (tile, worker),
Google Sign-In, ảnh Unsplash và script giao diện inline; cần thử kỹ trên trình duyệt nên để sau.

**Rate limit trong bộ nhớ.** Mọi giới hạn tốc độ đếm trong bộ nhớ tiến trình; đúng khi chạy một máy chủ (như bản demo),
cần bộ nhớ dùng chung nếu chạy nhiều máy chủ.

**IPN VNPAY chưa chạy thật.** Sandbox chạy local nên VNPAY không gọi được IPN; đơn được xác nhận qua trang kết quả
(cùng luồng xử lý, có kiểm chữ ký). Trường hợp trả trùng (lỗi 1) mới kiểm bằng test, chưa thử với sandbox.

**SePay chưa chạy sandbox thật.** Chưa có khóa sandbox nên SePay (form thanh toán, API tra đơn, IPN) mới kiểm bằng test
dựa trên ví dụ trong tài liệu của SePay. Khóa chống ghi trùng là `sepay-{mã đơn}` vì tài liệu không nói mã giao dịch của
IPN có trùng với của API tra đơn (xem [sepay.md](../setup/sepay.md)); đánh đổi: SePay thu hai lần cho cùng mã đơn thì lần
sau không tự vào hàng chờ hoàn tiền. SePay đòi `order_invoice_number` duy nhất nên khách thanh toán lại qua SePay cho
cùng đơn có thể bị SePay từ chối; khi đó vẫn trả được bằng VNPAY hoặc mô phỏng. Buổi demo dùng VNPAY.
