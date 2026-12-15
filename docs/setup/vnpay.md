# Thanh toán VNPAY (sandbox)

Thanh toán **mô phỏng** chạy được không cần mạng, nhưng chỉ bật khi `Booking:SimulatedPaymentEnabled` (Development bật
sẵn, xem [BAN-GIAO.md](../BAN-GIAO.md) mục 3). VNPAY sandbox là cổng thanh toán thật đã chạy thử, cả bốn phần đã xong:

| Phần | Nội dung | Trạng thái |
|---|---|---|
| A | `VnPayPaymentGateway`: tạo URL thanh toán, ký và kiểm chữ ký HMAC-SHA512 | Xong, có test |
| B | `InitiateVnPayAsync`, `ConfirmVnPayAsync`, `VnPayConfirmDecision` | Xong, có test |
| C | Endpoint khởi tạo, IPN và verify-return | Xong, có test; đã chạy với sandbox thật 07/12/2026 (qua return) |
| D | Nút VNPAY trong `PaymentPanel`, trang `/payment/result` | Xong; đã chạy với sandbox thật 07/12/2026 |

Nút "Thanh toán qua VNPAY" chỉ hiện với đơn có giữ chỗ (tour, vé deal), vì hạn giữ chỗ được dùng làm
`vnp_ExpireDate`. Đơn khách sạn và vé thường vẫn chỉ có thanh toán mô phỏng. Các endpoint:

| Endpoint | Ai gọi | Ghi chú |
|---|---|---|
| `POST /api/bookings/{id}/pay/vnpay` | Khách đã đăng nhập | Trả `{ data: { type: "redirect", redirectUrl } }` |
| `GET /api/payments/vnpay/ipn` | Máy chủ VNPAY | Trả `{ RspCode, Message }` theo chuẩn VNPAY (00, 01, 02, 04, 97) |
| `GET /api/payments/vnpay/return` | Trang `/payment/result`, chuyển nguyên query VNPAY | Trả `{ data: { status, bookingId, message } }`, `status` là `paid`, `failed` hoặc `refund_needed`; sai chữ ký trả 400 |

IPN và return dùng chung một luồng xử lý, idempotent theo `vnp_TxnRef`: cái nào đến trước thì xác nhận đơn, cái đến
sau đọc lại kết quả đã ghi. Ở sandbox, VNPAY không gọi được IPN vào `localhost`, nên trang return là đường xác nhận
chính khi chạy local. Thanh toán thất bại (khách hủy, thẻ bị từ chối...) được ghi `payments.status = failed`; đơn vẫn
thanh toán lại được cho tới khi hết hạn giữ chỗ.

URL IPN khai báo trong trang quản trị merchant sandbox, dạng `https://<tên miền public>/api/payments/vnpay/ipn`.

## 1. Lấy thông tin sandbox

Đăng ký tài khoản merchant sandbox tại <https://sandbox.vnpayment.vn/devreg/>. VNPAY gửi email gồm
**mã website (TMN code)** và **chuỗi bí mật (HashSecret)**. HashSecret là bí mật: không dán vào chat, issue,
tài liệu hay commit.

## 2. Đặt user-secrets

Chạy trong `backend/src/TravelHub.Api`. Tên section là `Vnpay`:

```powershell
dotnet user-secrets set "Vnpay:TmnCode" "<TMN_CODE>"
dotnet user-secrets set "Vnpay:HashSecret" "<HASH_SECRET>"
```

Khóa không bí mật, đã có mặc định:

| Khóa | Mặc định |
|---|---|
| `Vnpay:BaseUrl` | `https://sandbox.vnpaytest.vn/paymentv2/vpcpay.html` (phải đúng domain ghi trong email VNPAY) |
| `Vnpay:ReturnUrl` | `http://localhost:3000/payment/result` |

Chạy backend ở môi trường **Development** (ví dụ `ASPNETCORE_ENVIRONMENT=Development dotnet run`): môi trường khác
không đọc user-secrets nên VNPAY báo chưa cấu hình.

Thiếu `TmnCode` hoặc `HashSecret` thì backend vẫn khởi động, ghi một cảnh báo vào log và chỉ dùng thanh toán
mô phỏng. Khởi động lại backend sau khi đặt secrets.

## Kết quả chạy thử sandbox (07/12/2026)

Chạy local (`localhost`, không có IPN), thẻ test NCB:

| Đơn | Lần thanh toán | Kết quả |
|---|---|---|
| 52 (tour) | Lần 1: khách hủy trên trang VNPAY | `payments.status = failed`, `vnp_ResponseCode = 24`; đơn vẫn chờ thanh toán |
| 52 (tour) | Lần 2: thẻ NCB | `succeeded`, `vnp_ResponseCode = 00`; đơn `confirmed` trong hạn giữ chỗ |
| 53 (tour) | Thẻ NCB | `succeeded`, đơn `confirmed` |

`gateway_meta` chỉ lưu tham số VNPAY trả về (có `vnp_SecureHash` là chữ ký, không phải HashSecret). IPN chưa chạy thật
vì cần URL public.

## 3. Quy tắc nghiệp vụ

- Số tiền luôn do server tính lại, không lấy từ frontend hay từ tham số VNPAY trả về.
- Chữ ký của mọi callback phải được kiểm tra trước khi đọc dữ liệu.
- Tour: hạn giữ chỗ (`bookings.hold_expires_at`) được kiểm tra lại khi xác nhận. Nếu VNPAY báo đã thu tiền
  nhưng đơn đã hết hạn và chỗ đã trả lại, thanh toán chuyển `refund_needed`; nhân viên hoàn tiền thủ công trên
  trang quản trị merchant của VNPAY (hệ thống không tự hoàn).
- `payments.gateway_meta` lưu tham số callback để đối soát, **không bao giờ** chứa HashSecret.

## Database

Cột `gateway_meta` và trạng thái `refund_needed` do migration 011 tạo; xem
[thứ tự migration](../database/migrations.md).
