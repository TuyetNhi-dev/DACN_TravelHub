# Gửi email OTP qua Gmail SMTP

Email dùng cho mã OTP đăng ký (6 số, hiệu lực 10 phút, sai 5 lần thì mã bị hủy, gửi lại tối đa 1 lần/60 giây)
và mã đặt lại mật khẩu. Đã đóng form đăng ký thì nhập mã tại `/xac-thuc-email`.
Email đơn hàng: một email khi tạo đơn tour (giữ chỗ, hạn thanh toán) và một email khi đơn thanh toán xong (mô phỏng
hoặc VNPAY; đơn tour kèm liên kết vé điện tử). Gửi lỗi chỉ ghi log, đơn vẫn được lưu.
Nếu chưa cấu hình email, backend vẫn chạy nhưng không gửi được mã hay email đơn hàng.

## 1. Tạo Mật khẩu ứng dụng Gmail

Dùng một Gmail riêng của nhóm.

1. Bật **Xác minh 2 bước**: <https://myaccount.google.com/signinoptions/twosv>
2. Tạo **Mật khẩu ứng dụng**: <https://myaccount.google.com/apppasswords>, đặt tên "SaiHanh".
   Google hiện 16 chữ cái thường. Đây **không phải** mật khẩu Gmail.

## 2. Đặt user-secrets

Chạy trong `backend/src/TravelHub.Api`:

```powershell
dotnet user-secrets set "Email:Username" "<GMAIL_CUA_NHOM>"
dotnet user-secrets set "Email:Password" "<APP_PASSWORD>"
```

Khóa tùy chọn (đã có mặc định):

| Khóa | Mặc định |
|---|---|
| `Email:Host` | `smtp.gmail.com` |
| `Email:Port` | `587` |
| `Email:FromAddress` | bằng `Email:Username` |
| `Email:FromName` | `SàiHành` |
| `Email:FrontendBaseUrl` | `http://localhost:3000` (đổi khi deploy) |

Khởi động lại backend sau khi đặt secrets.

## Lỗi thường gặp

| Lỗi SMTP | Nguyên nhân |
|---|---|
| `534 5.7.9 Application-specific password required` | Đang dùng mật khẩu Gmail thường thay cho Mật khẩu ứng dụng |
| `535 5.7.8 Username and Password not accepted` | Sai tài khoản hoặc sai Mật khẩu ứng dụng |

Gặp 535: kiểm tra `Email:Password` có đúng **16 ký tự** không (Mật khẩu ứng dụng là 16 chữ cái; dán bỏ dấu cách).
Đo độ dài mà không in giá trị ra màn hình:

```bash
dotnet user-secrets list | grep '^Email:Password' | cut -d' ' -f3- | tr -d '\n' | wc -c
```

Ngày 07/12/2026 email không gửi được vì `Email:Password` lưu chuỗi 26 ký tự (không phải Mật khẩu ứng dụng); tạo
Mật khẩu ứng dụng mới và đặt lại là gửi được. Đổi user-secrets xong phải khởi động lại backend.

## Database

Bảng mã OTP do migration 002, 003 và 014 tạo; xem [thứ tự migration](../database/migrations.md).
