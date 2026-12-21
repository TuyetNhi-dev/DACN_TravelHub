# SàiHành (TravelHub)

Website đặt tour, khách sạn và vé máy bay theo mô hình đại lý lữ hành trực tuyến. Đồ án chuyên ngành, nhóm 3 người.

- **Tour** có tồn chỗ thật: đặt tour giữ chỗ trong 10 phút (một câu `UPDATE` có điều kiện, không bán quá số chỗ),
  thanh toán trong hạn thì đơn được xác nhận, quá hạn thì tác vụ nền trả chỗ. Có chốt đoàn, danh sách đoàn + Excel,
  check-in bằng QR, email nhắc trước khởi hành.
- **Khách sạn và vé máy bay** là báo giá của đối tác: đơn chờ nhân viên xác nhận với đối tác rồi khách mới thanh
  toán. Riêng **vé deal** có quỹ ghế theo hợp đồng nên giữ ghế và xác nhận ngay như tour.
- **Tài khoản:** đăng ký bằng mã OTP qua email hoặc đăng nhập Google. 4 vai trò CUSTOMER, STAFF, BRANCH_MANAGER,
  ADMIN; nhân viên và quản lý làm việc theo phạm vi chi nhánh, mọi thao tác ghi trong trang quản trị có nhật ký
  ([ma trận quyền](docs/architecture/role-matrix.md)).
- **Thanh toán:** VNPAY sandbox (đã chạy thử), SePay (có code, chưa chạy sandbox thật) và thanh toán mô phỏng chạy
  được không cần mạng, chỉ bật ở môi trường Development (`Booking:SimulatedPaymentEnabled`).
- **Trợ lý Hành:** trợ lý AI (Gemini, tool calling chỉ đọc) tìm tour, tư vấn chính sách, xem thời tiết.

## Công nghệ

| Phần | Công nghệ |
|---|---|
| Frontend | Next.js (App Router), React, TypeScript, Tailwind CSS |
| Backend | ASP.NET Core minimal API (.NET 10), MySqlConnector, SQL viết tay |
| Database | MySQL 8.4 chạy bằng Docker trên máy |
| Kiểm thử | xUnit (backend), `node --test` (frontend), ESLint |

## Chạy nhanh (macOS)

Cần Node.js, npm, .NET SDK 10 và Docker Desktop. Cài database và user-secrets lần đầu theo
[BAN-GIAO.md](docs/BAN-GIAO.md) mục 1 (Windows cũng được ghi ở đó).

```bash
# Lần đầu: cài thư viện frontend và tạo file cấu hình frontend
npm --prefix frontend install
cp frontend/.env.example frontend/.env.local

# Chạy cả frontend và backend từ thư mục gốc (backend ở môi trường Development)
npm run dev
```

Mở <http://localhost:3000>. Backend chạy tại <http://localhost:5108>.
Nhấn Ctrl+C để dừng cả hai; nếu một tiến trình dừng, tiến trình còn lại cũng dừng theo.

## Tài liệu

| Tài liệu | Nội dung |
|---|---|
| [docs/BAN-GIAO.md](docs/BAN-GIAO.md) | **Bắt đầu ở đây:** cài máy mới, chạy, reset dữ liệu demo, lỗi hay gặp, hạn chế đã biết |
| [docs/demo/kich-ban-demo.md](docs/demo/kich-ban-demo.md) | Kịch bản demo từng bước |
| [docs/van-de-ky-thuat.md](docs/van-de-ky-thuat.md) | Các vấn đề kỹ thuật và cách giải quyết (bán trùng chỗ, VNPAY, phân quyền…) |
| [docs/ROADMAP.md](docs/ROADMAP.md) | Lộ trình và trạng thái công việc |
| **Cài đặt** | |
| [docs/setup/backend.md](docs/setup/backend.md) | .NET, user-secrets, các khóa cấu hình |
| [docs/setup/database.md](docs/setup/database.md) | MySQL bằng Docker (TLS VerifyFull) |
| [docs/setup/email.md](docs/setup/email.md) | Gmail SMTP gửi mã OTP và email đơn hàng |
| [docs/setup/google-sign-in.md](docs/setup/google-sign-in.md) | Đăng nhập bằng Google |
| [docs/setup/vnpay.md](docs/setup/vnpay.md) | Thanh toán VNPAY sandbox |
| [docs/setup/sepay.md](docs/setup/sepay.md) | Thanh toán SePay |
| [docs/setup/ai-assistant.md](docs/setup/ai-assistant.md) | Trợ lý Hành (Gemini) |
| [docs/setup/deploy.md](docs/setup/deploy.md) | Bản demo công khai qua Cloudflare Tunnel từ Mac; Dockerfile và hướng dẫn lên cloud |
| **Kiến trúc** | |
| [docs/architecture/overview.md](docs/architecture/overview.md) | Cấu trúc frontend, backend và nghiệp vụ cốt lõi |
| [docs/architecture/diagrams.md](docs/architecture/diagrams.md) | Sơ đồ thành phần, tầng backend, luồng đặt tour |
| [docs/architecture/api.md](docs/architecture/api.md) | Danh sách endpoint |
| [docs/architecture/role-matrix.md](docs/architecture/role-matrix.md) | Ma trận quyền 5 tác nhân |
| [docs/architecture/decisions/](docs/architecture/decisions/) | Quyết định kỹ thuật (database, vai trò, phạm vi chi nhánh) |
| [docs/architecture/security-review.md](docs/architecture/security-review.md) | Rà soát bảo mật |
| **Database** | |
| [docs/database/migrations.md](docs/database/migrations.md) | Thứ tự chạy migration, seed và cách kiểm tra |
| [docs/database/backup-restore.md](docs/database/backup-restore.md) | Sao lưu và khôi phục |
| **Kiểm thử** | |
| [docs/testing/README.md](docs/testing/README.md) | Lệnh kiểm tra, kiểm thử giao diện và luồng đầu-cuối |
| [docs/testing/assistant-eval-report.md](docs/testing/assistant-eval-report.md) | Kết quả đánh giá trợ lý Hành |
| **Thiết kế** | |
| [docs/design/theme.md](docs/design/theme.md) | Sáng/tối, token màu, quy ước CSS |
| [docs/design/ui-references.md](docs/design/ui-references.md) | Nguồn thiết kế, ma trận kích thước màn hình |
| [docs/design/departure-region.md](docs/design/departure-region.md) | Chọn khu vực khởi hành |
| [docs/design/image-credits.md](docs/design/image-credits.md) | Nguồn ảnh |

Quy tắc làm việc cho người và AI: [AGENTS.md](AGENTS.md).
