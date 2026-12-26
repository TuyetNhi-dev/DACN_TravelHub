# Bàn giao SàiHành (TravelHub)

Tài liệu cho người tiếp quản dự án **không có trợ lý AI**: cài máy mới, chạy, chuẩn bị buổi demo, sửa lỗi thường gặp,
chạy test và biết sửa code ở đâu. Cập nhật 15/12/2026. Hạn chốt tính năng 18/12/2026; database trên Aiven hết hạn
21/12/2026, từ đó **chỉ dùng MySQL Docker trên máy**.

Quy tắc chung: không ghi mật khẩu, khóa hay token vào repo, ảnh chụp hay tin nhắn. Bí mật để ở **user-secrets** (backend)
hoặc file `.env` (Docker, đã gitignore). Không bao giờ chạy `docker compose down -v` trên máy đang giữ dữ liệu demo
(lệnh này xóa sạch database).

## 1. Cài máy mới

### 1.1. Phần mềm cần có

| Phần mềm | macOS | Windows |
|---|---|---|
| Git | có sẵn hoặc `xcode-select --install` | Git for Windows (kèm **Git Bash**, cần cho các script `.sh`) |
| .NET SDK 10 | tải ở dotnet.microsoft.com | như macOS |
| Node.js LTS (kèm npm) | tải ở nodejs.org | như macOS |
| Docker Desktop | tải ở docker.com, mở app và chờ "Engine running" | như macOS (bật WSL 2 khi được hỏi) |
| Python 3 | có sẵn (`python3`) | cài từ python.org, tích "Add to PATH" (chỉ cần cho script mật khẩu demo) |

Kiểm tra: `dotnet --version` (10.x), `node --version`, `docker --version`.

### 1.2. Lấy code và cài thư viện

```bash
git clone https://github.com/TuyetNhi-dev/DACN_TravelHub.git
cd DACN_TravelHub
npm --prefix frontend install
cp frontend/.env.example frontend/.env.local        # Windows PowerShell: Copy-Item frontend/.env.example frontend/.env.local
```

### 1.3. MySQL bằng Docker

Chạy ở thư mục gốc repo (Windows: dùng **Git Bash** cho dòng `bash`).

```bash
cp .env.example .env                 # rồi mở .env, đặt LOCAL_DB_ROOT_PASSWORD và LOCAL_DB_PASSWORD (tự chọn)
bash database/local/make-certs.sh    # tạo chứng chỉ TLS riêng của máy trong .local/mysql-certs/ (một lần)
docker compose up -d
docker compose ps                    # chờ cột STATUS báo "healthy" (lần đầu 1–2 phút)
```

Lần đầu, Docker tự chạy **mọi migration rồi mọi seed** (`database/local/init-db.sh`). Muốn có dữ liệu demo (khách demo,
đơn mẫu, tài khoản nhân viên) thì chạy thêm mục 3.

### 1.4. Khóa cấu hình backend (user-secrets)

Chạy trong `backend/src/TravelHub.Api`. Lệnh giống nhau trên macOS và Windows.

```bash
cd backend/src/TravelHub.Api
dotnet user-secrets set "Database:Host" "localhost"
dotnet user-secrets set "Database:Port" "3307"
dotnet user-secrets set "Database:Username" "saihanh_app"
dotnet user-secrets set "Database:Password" "<LOCAL_DB_PASSWORD trong .env>"
dotnet user-secrets set "Database:Name" "saihanh_db"
dotnet user-secrets set "Database:SslCa" "<ĐƯỜNG DẪN TUYỆT ĐỐI>/DACN_TravelHub/.local/mysql-certs/ca.pem"
dotnet user-secrets list      # chỉ để xem TÊN khóa; đừng chụp hay gửi kết quả
```

| Khóa | Bắt buộc? | Thiếu thì sao | Hướng dẫn |
|---|---|---|---|
| `Database:Host`, `Port`, `Username`, `Password`, `Name`, `SslCa` | **Có** | Mọi API dùng database trả 503 | [database.md](setup/database.md) |
| `Ticket:SigningKey` | Nên có | Trang vé QR trả 503, check-in không quét QR (vẫn check-in theo danh sách) | [backend.md](setup/backend.md) |
| `Email:Username`, `Email:Password` | Nên có | Không gửi được OTP đăng ký, email đơn hàng | [email.md](setup/email.md) (Mật khẩu ứng dụng Gmail 16 ký tự) |
| `Ai:GeminiApiKey` | Không | Trợ lý Hành báo "tạm không khả dụng", phần còn lại chạy bình thường | [ai-assistant.md](setup/ai-assistant.md) |
| `Google:ClientId` | Không | Ẩn nút "Tiếp tục với Google" | [google-sign-in.md](setup/google-sign-in.md) |
| `Vnpay:TmnCode`, `Vnpay:HashSecret`, `Vnpay:BaseUrl` | Không | Nút VNPAY báo chưa cấu hình; thanh toán mô phỏng vẫn chạy | [vnpay.md](setup/vnpay.md) |
| `SePay:MerchantId`, `SePay:MerchantSecretKey`, `SePay:IpNSecretKey` | Không | Như VNPAY | [sepay.md](setup/sepay.md) |
| `Duffel:TestAccessToken` | Không | Tắt tìm chuyến bay sandbox | [flight-search-sandbox.md](setup/flight-search-sandbox.md) |

Tạo `Ticket:SigningKey` (một lần, chuỗi ngẫu nhiên ≥ 32 ký tự):

```bash
dotnet user-secrets set "Ticket:SigningKey" "$(openssl rand -base64 48)"      # macOS, Git Bash
```

**Đổi bất kỳ khóa nào phải khởi động lại backend.**

## 2. Chạy

```bash
npm run dev        # ở thư mục gốc: chạy cả backend (http://localhost:5108) và frontend (http://localhost:3000)
```

Mở <http://localhost:3000>. Ctrl+C dừng cả hai. Chạy riêng:

| Phần | Lệnh |
|---|---|
| Backend | `dotnet run --project backend/src/TravelHub.Api --launch-profile http` |
| Frontend | `npm --prefix frontend run dev` |
| Bản build cho buổi demo (nhanh hơn, không cần mạng để tải font) | `npm --prefix frontend run build` rồi `npm --prefix frontend start` |

Kiểm tra backend: `curl http://localhost:5108/api/health/database` trả `{"status":"ok",…}`.

Cho người ở xa xem thử (bản công khai qua Cloudflare Tunnel, DB riêng `saihanh_public`): `scripts/demo/public-demo.sh`,
xem [setup/deploy.md](setup/deploy.md).

## 3. Sáng ngày demo: reset dữ liệu demo

**Reset vào sáng ngày demo** (không reset hôm trước): seed tính ngày theo lúc chạy, ví dụ đơn DEMO-0005…0007 khởi
hành "ngày mai" để demo check-in, và reset xóa mọi đơn thử của tài khoản demo. Ở thư mục gốc repo, Docker đang chạy.
Sao lưu trước (mục 6.3), rồi:

```bash
docker exec -i saihanh-mysql sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot saihanh_db' < database/seeds/demo/000_reset_demo.sql
docker exec -i saihanh-mysql sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot saihanh_db' < database/seeds/demo/001_demo_operations.sql
docker exec -i saihanh-mysql sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot saihanh_db' < database/seeds/demo/002_demo_stats.sql
```

Thứ tự bắt buộc: **000 → 001 → 002 → đặt mật khẩu demo** (bên dưới). Seed 001 cần migration 025 (mục 6.2). 002 tạo 28 đơn DEMO-S… rải trong 58 ngày qua
trên 4 chi nhánh cho trang Thống kê; cần khách demo của 001; chạy lại khi đã có thì không thêm gì.

Sau đó **đặt lại mật khẩu demo** (reset tạo lại 4 khách demo với mật khẩu cũ trong seed). Chép mật khẩu demo của nhóm
vào clipboard rồi chạy (mật khẩu không hiện ra màn hình, không vào lịch sử lệnh; clipboard được xóa sau):

```bash
DEMO_PASSWORD="$(pbpaste)" scripts/demo/set-demo-password.sh; pbcopy < /dev/null        # macOS
DEMO_PASSWORD="$(cat /dev/clipboard)" scripts/demo/set-demo-password.sh                 # Windows, Git Bash
```

Kết quả đúng: "Đã đặt mật khẩu demo cho 7/7 tài khoản". Mật khẩu cần 12–128 ký tự.

**Email nhắc trước khởi hành (chỉ máy demo).** Tác vụ nền gửi email nhắc **mặc định tắt**, vì DB local có thể chứa
tài khoản người thật (thành viên nhóm, người thử): bật nhầm là họ nhận email thật. Chỉ bật trên máy demo, bằng
user-secrets (không sửa `appsettings.json`), rồi khởi động lại backend:

```bash
cd backend/src/TravelHub.Api
dotnet user-secrets set "Booking:ReminderEnabled" "true"     # bật
dotnet user-secrets remove "Booking:ReminderEnabled"         # tắt lại sau buổi demo
```

Tắt thì backend ghi log "Departure reminders are off" và không quét DB; nút "Gửi nhắc thử" của ADMIN vẫn dùng được
(chỉ gửi tới email của admin).

**Thanh toán mô phỏng (`Booking:SimulatedPaymentEnabled`).** Nút "Thanh toán (mô phỏng)" xác nhận đơn mà không trừ
tiền, nên **mặc định tắt** (`appsettings.json` không bật). Môi trường Development (`npm run dev`, `--launch-profile
http`) bật sẵn trong `appsettings.Development.json`, nên máy demo không cần làm gì. Khi tắt: nút mô phỏng không hiện
trên trang đơn, gọi thẳng `POST /api/bookings/{id}/pay` trả 403 `simulated_payment_disabled`; khách chỉ còn VNPAY và
SePay. Muốn đổi trên một máy mà không sửa file thì dùng user-secrets (chỉ có tác dụng ở Development) rồi khởi động lại
backend:

```bash
cd backend/src/TravelHub.Api
dotnet user-secrets set "Booking:SimulatedPaymentEnabled" "false"   # tắt, thử như khi chạy thật
dotnet user-secrets remove "Booking:SimulatedPaymentEnabled"        # về mặc định Development (bật)
```

Chạy thật (Production) thì giữ tắt; nếu buộc phải bật, đặt biến môi trường `Booking__SimulatedPaymentEnabled=true`.

| Tài khoản (`@saihanh.example`) | Vai trò |
|---|---|
| `demo01` … `demo04` | Khách (CUSTOMER) |
| `nhanvien.hn` | Nhân viên chi nhánh Hà Nội (STAFF) |
| `quanly.hn` | Quản lý chi nhánh Hà Nội (BRANCH_MANAGER) |
| `quantri` | Quản trị toàn quốc (ADMIN) |

Kịch bản trình bày từng bước: [demo/kich-ban-demo.md](demo/kich-ban-demo.md). Nhớ bước chuẩn bị **đặt giá em bé** cho
lịch sẽ demo (seed không đặt). Buổi demo dùng **thanh toán mô phỏng** hoặc **VNPAY sandbox** (thẻ test NCB trong
[vnpay.md](setup/vnpay.md)); SePay chưa chạy thử sandbox thật.

### Trong ngày demo

- **Không chạy bộ đánh giá trợ lý** (`assistant-eval.mjs`) và không thử trợ lý nhiều lần trước giờ demo: gói Gemini
  miễn phí có hạn mức theo phút và theo ngày, chạy bộ 46 câu xong là trợ lý dễ trả 503 ("tạm không khả dụng").
  Chỉ hỏi thử 1–2 câu để chắc trợ lý chạy.
- **Trợ lý lỗi lúc đang demo** (báo "tạm không khả dụng" hoặc trả lời quá lâu): không thử lại liên tục (càng tốn hạn
  mức). Nói: *"Trợ lý dùng gói AI miễn phí nên bị giới hạn số lượt; khi hết lượt, trợ lý tự báo tạm ngưng và chỉ khách
  sang hotline, phần đặt tour không phụ thuộc vào trợ lý."* Rồi chuyển ngay sang phần chính: tìm tour ở `/tour` (lọc
  theo ngày, điểm đến), trang tour (thời tiết, bản đồ, lịch khởi hành), đặt tour `/dat-tour`. Nếu cần nói về trợ lý,
  mở [testing/assistant-eval-report.md](testing/assistant-eval-report.md) (kết quả 43/45 với Gemini thật) và nêu các
  quy tắc an toàn: chỉ dùng công cụ chỉ-đọc, giá và mã giảm giá chỉ lấy từ dữ liệu, từ chối yêu cầu đổi quy tắc.
- **Không mạng**: thanh toán mô phỏng, đặt tour, check-in vẫn chạy (database trên máy); trợ lý, thời tiết, bản đồ, ảnh
  Unsplash, VNPAY và email cần mạng.

## 4. Lỗi hay gặp

| Triệu chứng | Nguyên nhân | Cách sửa |
|---|---|---|
| `npm run dev` báo cổng 3000 hoặc 5108 đang bận | Lần chạy trước chưa tắt | macOS: `lsof -ti tcp:5108 \| xargs kill` (thay 3000 nếu cần). Windows: `netstat -ano \| findstr :5108` rồi `taskkill /PID <số PID> /F` |
| Mọi trang báo lỗi tải dữ liệu, API trả 503 | Thiếu khóa `Database:*` hoặc `SslCa` sai | `dotnet user-secrets list` xem đủ 6 khóa `Database:*` chưa; `SslCa` phải là **đường dẫn tuyệt đối** tới `.local/mysql-certs/ca.pem` và file phải tồn tại. Chưa có file thì chạy lại `bash database/local/make-certs.sh` rồi `docker compose restart` |
| Đã đặt user-secrets mà backend vẫn 503 | Backend chạy ở môi trường **Production** (user-secrets chỉ được đọc ở Development), ví dụ chạy `dotnet run --no-launch-profile` | Chạy bằng `--launch-profile http` (hoặc `npm run dev`). Nếu buộc phải dùng `--no-launch-profile`: đặt biến môi trường `ASPNETCORE_ENVIRONMENT=Development` trước (macOS: `ASPNETCORE_ENVIRONMENT=Development dotnet run …`; PowerShell: `$env:ASPNETCORE_ENVIRONMENT="Development"`). Tham số `--environment` **không** có tác dụng ở đây |
| `Cannot connect to the Docker daemon` / `docker compose` báo lỗi, backend 503 | Docker Desktop chưa mở | Mở Docker Desktop, chờ "Engine running", `docker compose up -d`, chờ `healthy` |
| `docker compose up` báo thiếu `LOCAL_DB_ROOT_PASSWORD` | Chưa có file `.env` | Mục 1.3 |
| Trợ lý Hành báo "tạm không khả dụng" | Thiếu `Ai:GeminiApiKey`, hoặc **Gemini hết hạn mức** của gói miễn phí (giới hạn theo phút và theo ngày) | Chờ qua phút/ngày; hoặc đặt khóa Gemini của một tài khoản Google khác; hoặc đổi `Ai:GeminiModel` sang model khác trong gói miễn phí có hỗ trợ function calling (xem danh sách trong Google AI Studio). Nếu không kịp: demo phần còn lại, trợ lý không ảnh hưởng đặt tour |
| Không nhận được email OTP | `Email:Password` không phải Mật khẩu ứng dụng Gmail (Gmail trả lỗi 535) | Tạo Mật khẩu ứng dụng mới, đặt lại, khởi động lại backend ([email.md](setup/email.md)) |
| Đặt tour báo "Lịch khởi hành này chưa nhận em bé" | Lịch chưa có giá em bé | Đăng nhập `quanly.hn@`, `/admin/departures`, "Sửa", nhập giá em bé |
| Không đăng nhập được tài khoản demo | Vừa reset demo mà chưa đặt lại mật khẩu | Mục 3 |
| Đăng nhập xong bị đăng xuất sau khi khởi động lại backend | Phiên đăng nhập lưu trong bộ nhớ backend | Đăng nhập lại (hạn chế đã biết) |
| Trang vé điện tử báo lỗi 503 | Thiếu `Ticket:SigningKey` | Mục 1.4 |

## 5. Chạy test

| Phần | Lệnh (từ thư mục gốc) |
|---|---|
| Backend | `cd backend && dotnet build && dotnet test` (các test ghi database, lớp `*DatabaseTests`, báo "Skipped" là bình thường, xem dòng dưới) |
| Test ghi database thật (chỉ máy local, sao lưu trước) | `cd backend && SAIHANH_DB_TESTS=1 dotnet test --filter Database` |
| Frontend: lint, kiểu, test, build | `cd frontend && npm run lint && npx tsc --noEmit && node --test tests/*.test.cjs && npm run build` |
| Đánh giá trợ lý Hành với Gemini thật (tốn hạn mức, ~10 phút) | Backend đang chạy, rồi `node backend/tests/scripts/assistant-eval.mjs` ([assistant-eval.md](testing/assistant-eval.md)) |

`lint` không còn cảnh báo nào (15/12/2026); giữ ở 0. Hướng dẫn kiểm thử đầy đủ:
[testing/README.md](testing/README.md).

## 6. Database

### 6.1. Thêm thay đổi schema
Viết file migration đánh số mới trong `database/migrations/` (không sửa file cũ), chạy vào DB local:

```bash
docker exec -i saihanh-mysql sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot saihanh_db' < database/migrations/<file>.sql
```

Ghi vào bảng thứ tự trong [database/migrations.md](database/migrations.md).

### 6.2. Thứ tự hiện tại
Migration 001–029, seed 001–016, seed demo `database/seeds/demo/000` → `001` → `002`.

**Máy đã cài từ trước** phải chạy tay các migration mới, theo thứ tự, sau khi sao lưu (mục 6.3). Máy mới không cần:
`init-db.sh` tự chạy.

| Migration | Thêm gì | Thiếu thì |
|---|---|---|
| 024 | Index cho trang Thống kê | Trang Thống kê chậm hơn, vẫn chạy |
| 025 | Ghi chú từng khách, điểm/giờ tập trung của lịch, mốc đã gửi email nhắc | **Đặt tour lỗi** (backend ghi cột `booking_passengers.note`) |

```bash
docker exec -i saihanh-mysql sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot saihanh_db' < database/migrations/024_stats_indexes.sql
docker exec -i saihanh-mysql sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot saihanh_db' < database/migrations/025_tour_operations.sql
```

Chạy tay câu SQL có chữ tiếng Việt thì thêm `--default-character-set=utf8mb4` cho lệnh `mysql`, nếu không chữ bị lưu
sai mã (file seed và migration đã có `SET NAMES utf8mb4`).

### 6.3. Sao lưu và khôi phục

```bash
mkdir -p .local
docker exec saihanh-mysql sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysqldump -uroot --single-transaction --routines "$MYSQL_DATABASE"' > .local/backup_$(date +%Y%m%d-%H%M).sql
docker exec -i saihanh-mysql sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot saihanh_db' < .local/<file sao lưu>.sql   # khôi phục
```

Chi tiết: [database/backup-restore.md](database/backup-restore.md).

## 7. Cấu trúc thư mục: sửa ở đâu

| Muốn sửa | Ở đâu |
|---|---|
| Trang web (route) | `frontend/src/app/<đường dẫn>/page.tsx` (vd `dat-tour`, `don-hang`, `tour/[id]`, `admin/...`) |
| Giao diện từng phần | `frontend/src/components/<nhóm>/` (`tours`, `checkout`, `bookings`, `cart`, `admin`, `layout`, `ui`) |
| Gọi API từ frontend | `frontend/src/services/*.ts` (đọc JSON qua `lib/decode.ts`), qua `lib/api-client.ts` |
| Quy tắc, câu chữ dùng chung | `frontend/src/lib/` (vd `lib/booking/hold.ts`, `lib/booking/checkout.ts`) |
| Nội dung tĩnh (FAQ, chính sách, giới thiệu) | `frontend/src/data/*.ts`; sửa xong chạy `npm --prefix frontend run export:assistant-knowledge` để trợ lý Hành biết |
| CSS | `frontend/src/styles/*.css`, token màu `styles/tokens.css` |
| API backend | `backend/src/TravelHub.Api/Features/<Tính năng>/`: `*Endpoints.cs` (nhận, trả) → `*Service.cs` (nghiệp vụ) → `*Repository.cs` (SQL) |
| Đặt chỗ, giữ chỗ, thanh toán | `Features/Bookings/` (`BookingService`, `BookingPaymentService`, `BookingLifecycle`, `TourHoldExpiryJob`), `Features/Payments/` |
| Quản trị (admin) | `Features/Admin/` (quyền theo chi nhánh: `Admin/Access/`) |
| Trợ lý Hành | `Features/Assistant/` (quy tắc và system prompt: `AssistantRules.cs`; tool: `AssistantToolbox.cs`) |
| Cấu hình, đăng ký dịch vụ, bảo mật | `backend/src/TravelHub.Api/Configuration/` |
| Test | `backend/tests/TravelHub.Api.Tests/`, `frontend/tests/*.test.cjs` |
| Schema, dữ liệu mẫu | `database/migrations/`, `database/seeds/`, `database/seeds/demo/` |
| Tài liệu | `docs/` (lộ trình: `ROADMAP.md`; API: `architecture/api.md`; vai trò: `architecture/role-matrix.md`) |

Quy tắc viết code của nhóm: [AGENTS.md](../AGENTS.md).

## 8. Hạn chế đã biết

| Hạn chế | Ảnh hưởng | Ghi chú |
|---|---|---|
| Đăng nhập chỉ giới hạn số lần thử theo IP, chưa khóa theo tài khoản | Kẻ dò mật khẩu dùng nhiều IP | [security-review.md](architecture/security-review.md) |
| Chưa bật CSP đầy đủ (chỉ chống nhúng iframe) | | Cần thử kỹ bản đồ, Google Sign-In, ảnh |
| Phiên đăng nhập và giới hạn tốc độ lưu trong bộ nhớ backend | Khởi động lại backend là mọi người bị đăng xuất; chỉ đúng khi chạy **một** máy chủ | Đủ cho demo |
| IPN của VNPAY chưa chạy thật (cần URL công khai) | Đơn được xác nhận qua trang kết quả sau khi thanh toán | Cùng luồng kiểm chữ ký; thử được qua tunnel, [deploy.md](setup/deploy.md) |
| SePay chưa chạy sandbox thật; thanh toán lại SePay cho cùng mã đơn có thể bị SePay từ chối | Demo dùng VNPAY hoặc mô phỏng | [sepay.md](setup/sepay.md) |
| Khách sạn và vé máy bay là **báo giá** chờ đối tác xác nhận | Không hứa còn phòng/ghế; chỉ vé deal giữ ghế | Thiết kế có chủ ý |
| Trợ lý Hành dùng Gemini gói miễn phí | Có hạn mức; nội dung gửi đi có thể được Google dùng để cải thiện sản phẩm (đã che email, số điện thoại) | [ai-assistant.md](setup/ai-assistant.md) |
| 15 tour vẫn dùng ảnh minh họa (Buôn Ma Thuột, Mộc Châu, Pleiku, Tam Đảo, Bạc Liêu, Kiên Giang) | | [design/image-credits.md](design/image-credits.md) |
| Seed không đặt giá em bé cho lịch nào | Phải đặt tay trong admin trước khi demo em bé | Mục 3 |
| Bản nháp trang đặt tour lưu trong sessionStorage | Đăng xuất mà không đóng tab thì bản nháp vẫn còn trong tab đó | Đóng tab là mất |
| Thống kê: ngày hoàn tiền là ngày tạo khoản hoàn | Khoản hoàn VNPAY/SePay xác nhận ở kỳ sau vẫn trừ vào kỳ tạo yêu cầu; doanh thu thuần có thể âm | [api.md](architecture/api.md), mục Quản trị đơn |
| Email nhắc trước khởi hành **mặc định tắt** (`Booking:ReminderEnabled` = `false`) | Bật lên thì tác vụ nền gửi ngay khi backend chạy, một lần mỗi đơn đã thanh toán khởi hành trong 2 ngày tới; tài khoản demo `.example` không nhận được thư | Mục 3, [backend.md](setup/backend.md) |
| Thanh toán mô phỏng chỉ bật ở Development (`Booking:SimulatedPaymentEnabled`) | Chạy bản Production mà không đặt cờ thì không có nút mô phỏng; khách sạn và vé thường chỉ trả được bằng SePay | Mục 3 |
| Deploy lên máy chủ thật chưa làm; bản công khai chạy từ Mac qua Cloudflare Quick Tunnel | Link đổi mỗi lần chạy; Mac ngủ là link chết. Lên cloud phải cấu hình `KnownProxies` (ROADMAP 10.5) | [deploy.md](setup/deploy.md); có `backend/Dockerfile` |
