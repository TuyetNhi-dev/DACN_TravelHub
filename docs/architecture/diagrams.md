# Sơ đồ kiến trúc

Ba sơ đồ Mermaid (GitHub hiển thị trực tiếp; VS Code cần extension xem Mermaid). Mô tả bằng chữ nằm ở
[overview.md](overview.md), danh sách endpoint ở [api.md](api.md). Tên class và đường dẫn trong sơ đồ là tên thật
trong code, cập nhật 01/12/2026.

## 1. Thành phần hệ thống

```mermaid
flowchart LR
    browser["Trình duyệt"]
    subgraph fe["frontend/ · Next.js · cổng 3000"]
        pages["app/ (route)<br/>components → hooks → services"]
        rewrite["rewrite /api/:path*"]
    end
    subgraph be["backend/ · ASP.NET Core minimal API · cổng 5108"]
        api["Features/*<br/>Endpoint → Service → Repository"]
        job["TourHoldExpiryJob<br/>(tác vụ nền)"]
    end
    db[("MySQL 8<br/>database/migrations")]
    smtp["SMTP<br/>(email OTP, đơn hàng)"]
    vnpay["VNPAY sandbox"]
    google["Google Sign-In"]
    gemini["Gemini<br/>(trợ lý AI)"]

    browser -- "HTML, fetch /api/* cùng origin" --> pages
    pages --> rewrite --> api
    api -- "MySqlConnector, TLS VerifyFull,<br/>SQL tham số hóa" --> db
    job --> db
    api --> smtp
    api -- "URL thanh toán ký HMAC-SHA512" --> vnpay
    vnpay -- "IPN /api/payments/vnpay/ipn" --> api
    browser -- "chuyển sang trang VNPAY" --> vnpay
    api -- "xác minh ID token" --> google
    api -- "IAiProvider" --> gemini
```

Trình duyệt chỉ nói chuyện với Next.js. Lời gọi `/api/*` đi qua rewrite nên cookie phiên và CSRF là first-party.
VNPAY gọi thẳng backend (IPN) và đưa khách về `/payment/result` của frontend.

## 2. Các tầng backend

```mermaid
flowchart TB
    req(["HTTP request"])
    subgraph pipeline["Program.cs: pipeline chung"]
        direction LR
        fwd["UseForwardedHeaders"] --> cors["UseCors"] --> err["ApiErrorMiddleware<br/>(lỗi JSON chung)"]
        err --> authn["UseAuthentication /<br/>UseAuthorization"] --> rate["UseRateLimiter"]
    end
    subgraph feature["Features/Tên-nghiệp-vụ/"]
        endpoint["*Endpoints.cs<br/>mỏng: nhận request, lấy người dùng,<br/>RequireAuthorization, AntiforgeryFilter"]
        service["*Service.cs<br/>nghiệp vụ, kiểm tra dữ liệu,<br/>tự tính giá (không tin frontend)"]
        validator["*Rules.cs / *Validator.cs<br/>hàm thuần, có unit test"]
        repo["*Repository.cs<br/>SQL viết tay, tham số hóa"]
        dto["*Dtos.cs<br/>JSON camelCase"]
    end
    audit["Admin/Audit/AuditLogWriter<br/>(mọi thao tác ghi trong admin)"]
    data["Data/MySqlConnectionFactory"]
    db[("MySQL 8")]

    req --> pipeline --> endpoint
    endpoint --> service
    service --> validator
    service --> repo
    service -. "trang admin" .-> audit
    repo --> data --> db
    audit --> data
    service --> dto --> endpoint
```

Lỗi nghiệp vụ ném `ApiException` hoặc `ApiValidationException`; `ApiErrorMiddleware` đổi thành JSON chung với đúng
mã 400/401/403/404/409/429/503.

## 3. Luồng đặt tour và thanh toán VNPAY

```mermaid
sequenceDiagram
    autonumber
    actor K as Khách
    participant FE as Next.js
    participant BE as BookingEndpoints /<br/>VnPayEndpoints
    participant S as BookingService /<br/>BookingPaymentService
    participant DB as MySQL
    participant V as VNPAY
    participant M as SMTP

    K->>FE: Chọn lịch khởi hành, nhập khách
    FE->>BE: POST /api/bookings/tours
    BE->>S: CreateTourAsync
    S->>DB: Transaction: UPDATE tour_departures<br/>SET reserved_seats (có điều kiện còn chỗ)
    alt Hết chỗ
        DB-->>S: 0 dòng
        S-->>FE: 409
    else Còn chỗ
        S->>DB: INSERT bookings (pending, hold_expires_at)
        S->>M: Email "đang giữ chỗ"
        S-->>FE: Đơn + hạn giữ chỗ (đếm ngược)
    end
    K->>FE: Bấm "Thanh toán VNPAY"
    FE->>BE: POST /api/bookings/{id}/pay/vnpay
    BE->>S: InitiateVnPayAsync (kiểm tra lại hạn giữ chỗ)
    S-->>FE: URL VNPAY đã ký (TxnRef = mã đơn-thời gian)
    FE->>V: Chuyển khách sang trang thanh toán
    par IPN từ VNPAY
        V->>BE: GET /api/payments/vnpay/ipn
        BE->>S: HandleVnPayCallbackAsync
    and Khách quay về
        V->>FE: /payment/result?vnp_...
        FE->>BE: GET /api/payments/vnpay/return
        BE->>S: HandleVnPayCallbackAsync
    end
    Note over S: Kiểm chữ ký; xử lý một lần theo TxnRef,<br/>đường nào tới trước thắng, đường sau chỉ đọc lại
    S->>DB: payments = paid, bookings = confirmed
    S->>M: Email "đã thanh toán"
    S-->>FE: Kết quả hiển thị trên /payment/result

    Note over S,DB: Không thanh toán kịp: TourHoldExpiryJob hủy đơn<br/>và trả chỗ đúng một lần (FOR UPDATE)
```

Khách sạn và vé (trừ vé deal) không giữ chỗ: đơn ở `awaiting_supplier`, nhân viên xác nhận với đối tác rồi khách
mới thanh toán. Vé deal đi theo luồng giữ ghế giống tour, trừ vào quỹ ghế `flight_offers.sold_seats`.
