# Bản demo công khai và triển khai

Bản demo công khai chạy **ngay trên Mac demo** và được mở ra Internet bằng Cloudflare Quick Tunnel. Không cần máy
chủ, tài khoản hay thẻ. Phần 2 dành cho lúc muốn triển khai lên cloud sau này.

## 1. Bản công khai qua Cloudflare Quick Tunnel

```
khách → Cloudflare (HTTPS) → cloudflared trên Mac → Next.js 127.0.0.1:3000 → /api/* → backend localhost:5108 → MySQL
```

Chỉ frontend được mở qua tunnel. Backend nghe `localhost:5108`, MySQL nghe `127.0.0.1:3307`; cả hai không ra mạng
ngoài. Bản công khai dùng **DB riêng `saihanh_public`** (chỉ có dữ liệu demo) trong cùng container `saihanh-mysql`,
nên `saihanh_db` của buổi demo chính không bị đụng tới.

### Cài cloudflared (một lần)

Có Homebrew thì chạy `brew install cloudflared`. Không có Homebrew thì tải bản chạy sẵn về `~/tools`:

```bash
mkdir -p ~/tools && cd ~/tools
curl -L -o cloudflared.tgz https://github.com/cloudflare/cloudflared/releases/latest/download/cloudflared-darwin-$(uname -m | sed 's/x86_64/amd64/').tgz
tar -xzf cloudflared.tgz && rm cloudflared.tgz && chmod +x cloudflared && ./cloudflared --version
```

Script tìm `cloudflared` trong PATH trước, rồi đến `~/tools/cloudflared`.

### Tạo DB công khai (một lần)

```bash
scripts/demo/init-public-db.sh
DB_NAME=saihanh_public DEMO_PASSWORD="$(pbpaste)" scripts/demo/set-demo-password.sh; pbcopy < /dev/null
```

- Script đầu sao lưu `saihanh_db` ra `.local/`, tạo `saihanh_public` (utf8mb4), chạy mọi migration, seed catalog,
  rồi seed demo 000 → 001 → 002. Chỉ dùng file SQL trong repo, không dùng dump. `saihanh_app` chỉ được
  `SELECT, INSERT, UPDATE, DELETE` trên DB này.
- Mật khẩu demo của bản công khai nên **khác** mật khẩu demo local: ai có link đều tới được trang đăng nhập admin.
- Seed demo theo ngày hôm nay. Trước buổi chạy công khai: `RESEED_DEMO=1 scripts/demo/init-public-db.sh`.

### Mỗi lần chạy

```bash
# 1. Tắt backend local đang chạy (nếu có): script tự chạy backend cho bản công khai.
# 2. Frontend bản build, chỉ nghe máy này:
npm --prefix frontend run build && npm --prefix frontend start -- -H 127.0.0.1
# 3. Ở terminal khác:
scripts/demo/public-demo.sh
```

Script kiểm tra MySQL, DB `saihanh_public`, frontend (phải là `next start` và chỉ nghe `127.0.0.1:3000`), cổng 5108
trống. Sau đó script mở tunnel, đọc link `https://….trycloudflare.com`, chạy backend (Development, để đọc user-secrets)
với các biến môi trường dưới đây, rồi in link, mã QR (nếu có `qrencode`) và URL IPN. **Ctrl+C** tắt tunnel và
backend công khai; frontend phải tự tắt.

Các biến chỉ đặt cho tiến trình backend đó, nên user-secrets và bản local không đổi:

| Biến | Giá trị | Vì sao |
|---|---|---|
| `Database__Name` | `saihanh_public` | Không lộ tài khoản trong `saihanh_db` |
| `Vnpay__ReturnUrl` | `https://<tunnel>/payment/result` | Tên miền đổi mỗi lần chạy |
| `Email__FrontendBaseUrl` | `https://<tunnel>` | Link trong email đúng tên miền |
| `Google__ClientId` | rỗng | Tên miền tunnel không có trong Authorized origins; không có ClientId thì nút Google tự ẩn |
| `Ai__ChatsPerMinute` / `Ai__GlobalChatsPerMinute` | `3` / `10` | Giữ hạn mức Gemini cho buổi bảo vệ |
| `Booking__ReminderEnabled` | `false` | Không gửi email nhắc, kể cả khi user-secrets bật |
| `Booking__SimulatedPaymentEnabled` | `true` | Khách sạn và vé thường không có nút VNPAY; toàn bộ là dữ liệu minh họa |
| `PublicDemo__TrustForwardedProto` | `true` | Cookie có cờ Secure qua HTTPS của tunnel |

Chân trang tự hiện dòng "Bản demo đồ án — dữ liệu minh họa, thanh toán thử nghiệm" khi địa chỉ trang kết thúc bằng
`.trycloudflare.com` (`frontend/src/lib/public-demo.ts`). Bản local không có dòng này và không cần build riêng.

### VNPAY sandbox qua tunnel

- ReturnUrl đã được script đặt theo link mới.
- IPN: vào trang merchant sandbox của VNPAY, đặt IPN URL = `https://<tunnel>/api/payments/vnpay/ipn` (script in sẵn).
  Link đổi mỗi lần chạy, nên mỗi lần chạy lại phải dán lại. Xong buổi thì đặt lại như cũ.
- Thẻ test NCB và các bước: [vnpay.md](vnpay.md).

### Rủi ro và cách giảm

- **Ai có link đều vào được**, kể cả trang đăng nhập admin. Chỉ gửi link cho người cần, dùng mật khẩu demo riêng, tắt
  tunnel ngay khi xong (Ctrl+C).
- Next.js chạy với `-H 127.0.0.1`: nếu nghe `*:3000`, máy khác cùng Wi-Fi gọi thẳng được Next và tự đặt
  `X-Forwarded-For`. Script dừng nếu frontend nghe ra ngoài.
- IP khách: Cloudflare ghi IP thật vào cuối `X-Forwarded-For`, Next.js chuyển nguyên header sang backend, backend
  chỉ tin header từ loopback và chỉ một bước (`ForwardLimit = 1`). Vì vậy rate limit vẫn tính theo từng khách.
  Đã đo 21/12/2026: qua tunnel, 23 lần đăng nhập mỗi lần tự ghi một `X-Forwarded-For` giả khác nhau vẫn bị 429 từ lần
  thứ 21; gọi thẳng `127.0.0.1:3000` cùng lúc vẫn được (khác nhóm đếm).
- Backend chạy Development: header `X-Assistant-Tools` và tên DB ở `/api/health/database` hiện ra. Chấp nhận được với
  dữ liệu demo.
- Quick tunnel không có cam kết uptime; Mac ngủ hoặc mất mạng là link chết. Muốn Mac không ngủ: `caffeinate -d`.
- Link cố định cần tài khoản Cloudflare và tên miền riêng (named tunnel); hiện không dùng.

## 2. Triển khai lên cloud (sau này)

Backend có sẵn `backend/Dockerfile`: build nhiều tầng, chạy bằng user `app` (không phải root), nghe cổng 8080, mọi
cấu hình đọc từ biến môi trường, không chứa bí mật.

```bash
cd backend
docker build -t saihanh-api .
docker run --rm -p 127.0.0.1:18080:8080 -e Database__Host=… -e Database__Password=… saihanh-api
```

Đã thử trên Mac (21/12/2026): image build được, container chạy bằng uid 1654 (`app`), API trả JSON lỗi chung khi
chưa có DB. Container **không** nối được MySQL Docker local: chứng chỉ của MySQL local chỉ ghi `localhost` và
`127.0.0.1`, mà kết nối dùng TLS VerifyFull nên tên máy phải khớp.

Cần làm khi lên cloud:

1. **DB MySQL 8.4 có stored procedure** (seed demo dùng procedure; `SELECT … FOR UPDATE`, `CONVERT_TZ` với offset
   số). Tạo DB `utf8mb4_0900_ai_ci`, chạy migration và seed như `init-public-db.sh`. Không dùng được: gói free của
   Aiven (đã tắt 21/12/2026), TiDB (không có stored procedure).
2. **`Database__SslCa`** là đường dẫn file CA của nhà cung cấp DB, ví dụ một file trong `/etc/ssl/certs` của image.
   Không commit file CA vào repo.
3. **Proxy:** backend chỉ tin `X-Forwarded-For` từ loopback. Khi Next.js hoặc load balancer ở máy khác, phải thêm
   địa chỉ của nó vào `KnownProxies` (ROADMAP 10.5). Nếu không, mọi khách chung một IP trong rate limit. Ở Production
   cookie luôn có cờ Secure, nên backend phải biết request gốc là HTTPS (`X-Forwarded-Proto` từ proxy tin cậy), nếu
   không CSRF sẽ lỗi.
4. **Production không đọc user-secrets:** đặt mọi khóa bằng biến môi trường (`Database__*`, `Vnpay__*`, `Email__*`,
   `Ai__GeminiApiKey`, `Ticket__SigningKey`, `Google__ClientId`, `Cors__AllowedOrigins__0`), và
   `Booking__SimulatedPaymentEnabled` nếu cần.
5. **Phiên đăng nhập và rate limit lưu trong RAM:** chỉ chạy một instance; gói ngủ khi không dùng (ví dụ Render free
   ngủ sau 15 phút) làm mọi người bị đăng xuất và tác vụ trả chỗ quá hạn chạy trễ.
6. **Email:** Render free chặn cổng SMTP 465/587, nên OTP đăng ký và quên mật khẩu không gửi được ở gói đó.
7. Frontend: đặt `API_BASE_URL` trỏ tới backend; trình duyệt chỉ gọi tên miền của frontend, nên cookie SameSite=Strict
   và CSRF vẫn chạy.

## 3. Tắt sau khi xong

- Ctrl+C ở terminal `public-demo.sh`; tắt frontend; kiểm tra `lsof -nP -iTCP:3000 -iTCP:5108 -sTCP:LISTEN` trống.
- Đặt lại IPN URL trong trang merchant sandbox VNPAY.
- Không cần thì xóa DB công khai (sao lưu trước nếu muốn giữ):
  `docker exec saihanh-mysql sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot -e "DROP DATABASE saihanh_public"'`.
