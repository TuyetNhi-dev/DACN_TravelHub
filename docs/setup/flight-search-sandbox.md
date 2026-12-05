# Tìm chuyến bay trong sandbox

Trang `/ve-may-bay/sandbox` gọi Duffel test mode để thử luồng tìm kiếm. Kết quả được gắn nhãn thử nghiệm và không
được dùng để báo giá, giữ chỗ hoặc tạo đơn thật. Duffel Airways dùng lịch bay và giá mô phỏng.

## 1. Tạo test access token

1. Tạo tài khoản Duffel tại <https://app.duffel.com/>.
2. Chuyển dashboard sang **Test mode**.
3. Mở **Developers → Access tokens** và tạo test token. Token test bắt đầu bằng `duffel_test_`.

Không dùng live token ở endpoint sandbox. Backend từ chối token không có tiền tố test.

## 2. Lưu token ở backend

Chạy trong thư mục `backend/src/TravelHub.Api`:

```bash
dotnet user-secrets set "Duffel:TestAccessToken" "<DUFFEL_TEST_TOKEN>"
```

Khởi động lại backend sau khi lưu. Không đặt token trong frontend, không commit token vào Git và không gửi token qua
chat.

## 3. Thử tìm

Mở <http://localhost:3000/ve-may-bay/sandbox>. Màn hình mặc định dùng chặng `JFK` → `EWR`, một tuyến test được
Duffel tài liệu hóa để trả kết quả. Có thể đổi mã sân bay, ngày đi/về, số người lớn và hạng vé.

Backend có thể được gọi trực tiếp qua:

```text
GET /api/flights/sandbox/search?from=JFK&to=EWR&date=YYYY-MM-DD&cabin=economy&passengers=1
```

API chỉ tìm và hiển thị offer test. Không có endpoint đặt vé ở luồng sandbox này.

Tham khảo [Duffel test mode](https://duffel.com/docs/api/overview/test-mode/duffel-airways),
[tạo offer request](https://duffel.com/docs/api/offer-requests/create-offer-request) nếu cần.
