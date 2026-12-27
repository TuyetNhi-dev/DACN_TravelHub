# Cài đặt backend (ASP.NET Core)

Backend là ASP.NET Core minimal API trên .NET 10, truy cập MySQL bằng MySqlConnector với SQL viết tay.
Project nằm ở `backend/src/TravelHub.Api/`, test ở `backend/tests/TravelHub.Api.Tests/`.

## Yêu cầu

- .NET SDK 10
- MySQL 8.0.19 trở lên (xem [cài đặt database](database.md))

## Bí mật: dùng user-secrets

Không ghi mật khẩu, khóa hay chuỗi kết nối vào `appsettings*.json` hoặc bất kỳ file nào trong repo.
Mọi bí mật đặt bằng user-secrets, chạy trong `backend/src/TravelHub.Api`:

```powershell
cd backend/src/TravelHub.Api
dotnet user-secrets list          # xem các khóa đang có
dotnet user-secrets set "<Khóa>" "<giá trị>"
```

| Nhóm khóa | Hướng dẫn |
|---|---|
| `Database:*` | [database.md](database.md) |
| `Email:*` | [email.md](email.md) |
| `Google:ClientId` | [google-sign-in.md](google-sign-in.md) |
| `Vnpay:*` | [vnpay.md](vnpay.md) |
| `SePay:*` | [sepay.md](sepay.md) |
| `Ai:GeminiApiKey` | [ai-assistant.md](ai-assistant.md) |
| `Ticket:SigningKey` | Khóa ký mã QR vé điện tử (HMAC-SHA256), tối thiểu 32 ký tự ngẫu nhiên, xem bên dưới |

Tạo `Ticket:SigningKey` một lần cho mỗi môi trường (PowerShell) rồi đặt bằng user-secrets:

```powershell
$bytes = New-Object byte[] 48
[Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
$key = [Convert]::ToBase64String($bytes)
dotnet user-secrets set "Ticket:SigningKey" $key
```

Thiếu khóa thì backend vẫn chạy: trang vé của khách trả 503 và màn check-in tắt quét QR (vẫn check-in theo danh
sách được). **Đổi khóa làm mọi mã QR đã phát mất hiệu lực**, khách chỉ cần mở lại trang vé để có mã mới.

Khóa không bí mật, có giá trị mặc định (chỉ đặt khi cần đổi):

| Khóa | Mặc định | Ý nghĩa |
|---|---|---|
| `Booking:TourHoldMinutes` | `10` | Thời gian giữ chỗ tour trước khi đơn chưa thanh toán bị hủy |
| `Booking:DealHoldMinutes` | `10` | Thời gian giữ ghế vé deal |
| `Booking:HoldSweepSeconds` | `30` | Chu kỳ tác vụ nền quét đơn quá hạn |
| `Booking:SimulatedPaymentEnabled` | `false` (Development: `true`) | Cho phép "Thanh toán (mô phỏng)". Tắt thì nút không hiện và `POST /api/bookings/{id}/pay` trả 403 `simulated_payment_disabled`. Bật sẵn trong `appsettings.Development.json` cho demo; xem [BAN-GIAO.md](../BAN-GIAO.md) mục 3 |
| `Booking:ReminderEnabled` | `false` | Bật tác vụ nền gửi email nhắc trước khởi hành. **Mặc định tắt** (trong `appsettings.json`): DB local có thể chứa tài khoản người thật, bật nhầm là họ nhận email. Chỉ bật trên máy demo bằng user-secrets: `dotnet user-secrets set "Booking:ReminderEnabled" "true"` (trong `backend/src/TravelHub.Api`). Tắt thì tác vụ không quét DB, không gửi; nút "Gửi nhắc thử" của ADMIN vẫn dùng được |
| `Booking:ReminderDaysBefore` | `2` | Gửi email nhắc cho đơn tour đã xác nhận khởi hành từ ngày mai tới hôm nay + số ngày này (giờ VN) |
| `Booking:ReminderSweepMinutes` | `60` | Chu kỳ tác vụ nền gửi email nhắc trước khởi hành |
| `Booking:DateChangeTiers` | 15 ngày → 0%, 7 ngày → 10% | Phí đổi ngày khởi hành theo số ngày còn lại trước lịch hiện tại (danh sách `MinDaysBefore`, `FeePercent`, đặt cả bảng); dưới bậc thấp nhất không cho đổi |
| `Booking:Deposit:Enabled` | `true` | Cho phép đặt cọc đơn tour |
| `Booking:Deposit:MinDaysBeforeDeparture` | `15` | Số ngày tối thiểu từ lúc đặt tới ngày khởi hành để được đặt cọc |
| `Booking:Deposit:Percent` | `50` | Phần trăm tiền cọc trên tổng sau khuyến mãi (làm tròn lên 1.000 đ) |
| `Booking:Deposit:BalanceDueDaysBefore` | `7` | Hạn trả phần còn lại: hết ngày khởi hành − N (giờ Việt Nam); quá hạn tác vụ nền tự hủy theo chính sách hủy |
| `Booking:Deposit:ReminderDaysBefore` | `2` | Gửi một email nhắc trả phần còn lại trước hạn N ngày |
| `Booking:Deposit:ReminderEnabled` | `true` | Bật email nhắc trả phần còn lại (riêng với `Booking:ReminderEnabled` của nhắc khởi hành) |
| `Booking:PartnerPaymentHours` | `24` | Số giờ khách có để thanh toán đơn khách sạn/vé thường sau khi nhân viên xác nhận với đối tác; quá hạn thì tác vụ nền hủy đơn |
| `Cors:AllowedOrigins` | `http://localhost:3000` | Origin được phép gọi API trực tiếp |
| `Ai:ChatsPerMinute` | `6` | Số lượt chat với trợ lý Hành mỗi phút cho một tài khoản (khách chưa đăng nhập: một IP) |
| `Ai:GlobalChatsPerMinute` | `0` (không giới hạn) | Tổng lượt chat mỗi phút cho cả site; bản công khai đặt `10` ([deploy.md](deploy.md)) |
| `Ai:AdminChatsPerMinute` | `10` | Số lượt hỏi trợ lý vận hành (`/admin`) mỗi phút cho một tài khoản nhân viên ([admin-assistant.md](../architecture/admin-assistant.md)) |
| `PublicDemo:TrustForwardedProto` | `false` | Tin `X-Forwarded-Proto` từ loopback để cookie có cờ Secure khi chạy qua tunnel HTTPS ([deploy.md](deploy.md)) |

Thứ tự nạp cấu hình (sau ghi đè trước): `appsettings.json` → `appsettings.{Environment}.json` → user-secrets
(chỉ khi Development) → biến môi trường (ví dụ `Database__Name`) → tham số dòng lệnh.
Cấu hình đọc một lần khi khởi động: **đổi secrets thì phải khởi động lại backend**.

## Chạy

Từ thư mục gốc, cách nhanh nhất là `npm run dev` (chạy cả frontend và backend, xem [README](../../README.md)).
Chạy riêng backend:

```powershell
dotnet run --project backend/src/TravelHub.Api --launch-profile http
```

Backend nghe ở `http://localhost:5108`. Kiểm tra kết nối database:

```powershell
curl http://localhost:5108/api/health/database
# {"status":"ok","database":"<tên database>"}
```

Frontend gọi backend qua proxy cùng origin `/api/*` (biến `API_BASE_URL` trong `frontend/.env.local`, xem
`frontend/.env.example`), nên cookie phiên và CSRF luôn là first-party.

## Kiểm tra

```powershell
cd backend
dotnet build
dotnet test
```

Xem thêm [hướng dẫn kiểm thử](../testing/README.md).
